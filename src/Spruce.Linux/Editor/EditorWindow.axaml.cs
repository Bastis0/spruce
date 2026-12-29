using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Spruce.Core.Settings;
using Spruce.Linux.Editor.Tools;

namespace Spruce.Linux.Editor;

/// <summary>
/// The editor: tool bar, canvas, property bar and status line for one capture. Closing with unsaved changes asks inline
/// (the bar below the tool bar). As <c>Spruce.App</c>'s window; Wayland tells no window position, so only the size is kept.
/// </summary>
public partial class EditorWindow : Window, IEditorView, IEditorHandle
{
    private readonly EditorViewModel? model;
    private readonly SharedSettings? shared;
    private TextEditOverlay? textEditor;
    private Size normalSize;
    private bool forceClose;

    public EditorWindow() => InitializeComponent();

    public EditorWindow(EditorViewModel viewModel, SharedSettings shared) : this()
    {
        model = viewModel;
        this.shared = shared;
        var settings = shared.Current;
        viewModel.Grid = GridOptions.Get(settings, shared.Save);
        DataContext = viewModel;
        Title = viewModel.Title;
        Restore(settings.EditorWindowBounds);

        GridOptionsView.DataContext = viewModel.Grid;
        ToolList.ItemTemplate = new FuncDataTemplate<ITool>((tool, _) => ToolIcon(tool), supportsRecycling: false);
        ToolList.AddHandler(PointerPressedEvent, OnToolPressed, RoutingStrategies.Tunnel);
        Surface.Attach(viewModel, Scroller);
        textEditor = new TextEditOverlay(viewModel, Surface, OverlayLayer);
        // a click anywhere outside the text editor (also on the toolbar and the property bar) finishes the text first
        AddHandler(PointerPressedEvent, (_, e) => { if (textEditor.IsOpen && !textEditor.Contains(e.Source)) textEditor.Commit(); }, RoutingStrategies.Tunnel);
        GridToggle.IsChecked = viewModel.Grid.Visible;
        GridToggle.IsCheckedChanged += (_, _) => viewModel.Grid.Visible = GridToggle.IsChecked == true;
        viewModel.Grid.PropertyChanged += OnGridChanged;

        CloseSaveButton.Click += (_, _) => { if (viewModel.Save()) ForceClose(); }; // else the reason is in the status line; the bar stays
        CloseDiscardButton.Click += (_, _) => ForceClose();
        CloseCancelButton.Click += (_, _) => { CloseBar.IsVisible = false; Surface.Focus(); };
        CropConfirmButton.Click += (_, _) => { (viewModel.CanvasMode as CropMode)?.Confirm(); Surface.Focus(); };
        CropCancelButton.Click += (_, _) => { viewModel.CanvasMode?.Cancel(); Surface.Focus(); };
        CropResetButton.Click += (_, _) => { viewModel.ResetCrop(); Surface.Focus(); };

        viewModel.CloseRequested += ForceClose; // Übernehmen has saved already
        viewModel.FlushPendingInput = FlushInput;
        viewModel.RequestSavePath = AskSavePathAsync;
        viewModel.PropertyChanged += (_, e) =>
        {
            // a crop frame or the colour picker needs the keys
            if (e.PropertyName == nameof(EditorViewModel.CanvasMode) && viewModel.CanvasMode is not null) Surface.Focus();
        };

        AddHandler(KeyDownEvent, OnKeyDownFirst, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUpFirst, RoutingStrategies.Tunnel);
        AddHandler(ColorPickerButton.PickRequestedEvent, (_, e) => viewModel.BeginEyedropper(e.Apply));
        AddHandler(PropertyBar.DoneTypingEvent, (_, _) => Surface.Focus());
        ZoomBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Surface.Focus(); e.Handled = true; } };
        Opened += (_, _) => Surface.Focus();
        Deactivated += (_, _) =>
        {
            EditorInput.Current = KeyModifiers.None;
            Surface.SpaceHeld = false;
            Surface.CancelInput();
        };
        SizeChanged += (_, e) => { if (WindowState == WindowState.Normal) normalSize = e.NewSize; };
        Closing += OnClosing;
    }

    private EditorViewModel Model => model ?? throw new InvalidOperationException("Editor ohne Bild");

    internal EditorViewModel? ViewModel => model;

    // ---- window size ----------------------------------------------------------------------------------------

    private void Restore(WorkspaceWindowBounds? bounds)
    {
        if (bounds is null) return;
        Width = Math.Max(MinWidth, bounds.Width);
        Height = Math.Max(MinHeight, bounds.Height);
        if (bounds.Maximized) WindowState = WindowState.Maximized;
    }

    private void SaveBounds()
    {
        if (shared is null) return;
        var old = shared.Current.EditorWindowBounds ?? new WorkspaceWindowBounds(100, 70, 1100, 720);
        var size = normalSize.Width > 0 ? normalSize : new Size(old.Width, old.Height);
        // position is kept as it was: the settings file stays usable on Windows
        shared.Current.EditorWindowBounds = old with { Width = size.Width, Height = size.Height, Maximized = WindowState == WindowState.Maximized };
        try { shared.Save(); }
        catch (Exception ex) { AppLog.Error("Editor: Fenstergröße konnte nicht gespeichert werden", ex); }
    }

    // ---- tool bar -------------------------------------------------------------------------------------------

    private static Control ToolIcon(ITool tool)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(tool.IconData), StrokeThickness = 1.7, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
        };
        var icon = new Viewbox { Width = 22, Height = 22, Child = new Canvas { Width = 24, Height = 24, Children = { path } } };
        var chrome = new Border { Background = Brushes.Transparent, Child = icon };
        ToolTip.SetTip(chrome, tool.ToolTipText);
        return chrome;
    }

    /// <summary>A click on the active tool still cancels a crop frame or the colour picker.</summary>
    private void OnToolPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(ToolList).Properties.IsLeftButtonPressed) return;
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is not ITool tool) return;
        Model.CanvasMode?.Cancel();
        Model.ActiveTool = tool;
        e.Handled = true;
    }

    private void OnGridChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
        GridToggle.IsChecked = Model.Grid.Visible;

    // ---- closing --------------------------------------------------------------------------------------------

    public bool IsDirty => model?.IsDirty == true;

    /// <summary>Half-typed input (hex colour, number and zoom boxes) reaches the model when its box loses the focus.</summary>
    public void FlushInput()
    {
        textEditor?.Commit();
        if (FocusManager?.GetFocusedElement() is TextBox) Surface.Focus();
    }

    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Surface.Focus();
    }

    public void AskToSave() => CloseBar.IsVisible = true;

    public void WhenClosed(Action action) => Closed += (_, _) => action();

    public void SaveNow()
    {
        if (Model.Save()) return;
        Model.CanvasMode?.Cancel(); // a polygon with too few corners would keep everything else from being saved
        Model.Save();
    }

    private void ForceClose()
    {
        forceClose = true;
        Close();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (model?.IsChoosingPath == true) // closing now would lose the path the user is choosing
        {
            e.Cancel = true;
            forceClose = false; // the next ✕ asks again
            return;
        }
        if (!forceClose) FlushInput(); // typed text counts as a change before we ask
        if (!forceClose && IsDirty)
        {
            e.Cancel = true;
            AskToSave();
            return;
        }
        SaveBounds();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (model is null) return;
        model.CloseRequested -= ForceClose;
        model.Grid.PropertyChanged -= OnGridChanged; // the grid options outlive the window
        Surface.Detach();
        model.Dispose();
        SessionDefaults.Flush();
        GridOptions.FlushShared();
    }

    // ---- keyboard -------------------------------------------------------------------------------------------

    private void OnKeyDownFirst(object? sender, KeyEventArgs e)
    {
        EditorInput.Current = e.KeyModifiers;
        if (KeyBelongsToDropDown(e)) return;
        var typing = (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not null;
        if (EditorKeys.Handle(Model, this, e.Key, e.KeyModifiers, typing)) e.Handled = true;
    }

    /// <summary>
    /// While a list or drop-down is open its keys are its own: they must not move objects or close the editor. Esc closes
    /// just the drop-down.
    /// </summary>
    private bool KeyBelongsToDropDown(KeyEventArgs e)
    {
        var lists = this.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsDropDownOpen).ToList();
        var flyouts = this.GetVisualDescendants().OfType<Button>().Select(b => b.Flyout).Where(f => f?.IsOpen == true).ToList();
        if (lists.Count == 0 && flyouts.Count == 0) return false;
        if (e.Key == Key.Escape)
        {
            foreach (var list in lists) list.IsDropDownOpen = false;
            if (lists.Count == 0) foreach (var flyout in flyouts) flyout!.Hide();
            e.Handled = true;
        }
        return true;
    }

    private void OnKeyUpFirst(object? sender, KeyEventArgs e)
    {
        EditorInput.Current = e.KeyModifiers;
        if (e.Key == Key.Space && Surface.SpaceHeld)
        {
            Surface.SpaceHeld = false;
            e.Handled = true;
        }
    }

    public bool IsToolGestureActive => Surface.IsToolGestureActive;

    public bool IsTextEditing => textEditor?.IsOpen == true;

    public bool SpaceHeld
    {
        get => Surface.SpaceHeld;
        set => Surface.SpaceHeld = value;
    }

    public bool CancelToolGesture() => Surface.CancelToolGesture();

    public void Run(EditorCommand command)
    {
        var vm = Model;
        switch (command)
        {
            case EditorCommand.Commit: _ = vm.CommitAsync(); break;
            case EditorCommand.Save: vm.Save(); break;
            case EditorCommand.SaveAs: _ = vm.SaveAsAsync(); break;
            case EditorCommand.Undo: vm.Undo(); break;
            case EditorCommand.Redo: vm.Redo(); break;
            case EditorCommand.Copy: _ = vm.CopyToClipboardAsync(); break;
            case EditorCommand.Duplicate: vm.DuplicateSelection(); break;
            case EditorCommand.BringToFront: vm.BringToFrontCommand.Execute(null); break;
            case EditorCommand.BringForward: vm.BringForwardCommand.Execute(null); break;
            case EditorCommand.SendToBack: vm.SendToBackCommand.Execute(null); break;
            case EditorCommand.SendBackward: vm.SendBackwardCommand.Execute(null); break;
            case EditorCommand.SelectAll: vm.SelectAll(); break;
            case EditorCommand.FitToWindow: Surface.FitToWindow(capped: false); break;
            case EditorCommand.ActualSize: Surface.ZoomToActualSize(); break;
            case EditorCommand.ZoomIn: Surface.ZoomIn(); break;
            case EditorCommand.ZoomOut: Surface.ZoomOut(); break;
            case EditorCommand.StepEarlier: vm.MoveSelectedStep(-1); break;
            case EditorCommand.StepLater: vm.MoveSelectedStep(+1); break;
            case EditorCommand.ToggleGrid: vm.Grid.Visible = !vm.Grid.Visible; break;
        }
    }

    /// <summary>One step at a time: a drag, the question, a drawing tool, the selection; then close (asking if unsaved).</summary>
    public void Escape()
    {
        if (CancelToolGesture()) return;
        if (CloseBar.IsVisible) CloseBar.IsVisible = false;
        else if (Model.ActiveTool.Id != EditorViewModel.SelectToolId) Model.ActivateSelectTool();
        else if (Model.SelectedIds.Count > 0) Model.ClearSelection();
        else Close();
    }

    // ---- save as ----------------------------------------------------------------------------------------------

    /// <summary>The system save dialog: PNG or JPEG, starting in the last export folder (else Pictures).</summary>
    private async Task<string?> AskSavePathAsync(string suggestedName)
    {
        var settings = shared!.Current;
        var folder = settings.LastExportFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

        // Neither a default extension nor patterns: Avalonia would add ".png" after the dialog has asked about the bare
        // name, and an existing file would be overwritten unasked. ExportTo adds it itself and refuses then.
        var jpegType = new FilePickerFileType("JPEG-Bild (*.jpg;*.jpeg)") { MimeTypes = ["image/jpeg"] };
        var result = await StorageProvider.SaveFilePickerWithResultAsync(new FilePickerSaveOptions
        {
            Title = "Bild speichern unter",
            SuggestedFileName = suggestedName + ".png",
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(folder),
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType("PNG-Bild (*.png)") { MimeTypes = ["image/png"] }, jpegType],
        });
        if (result.File?.TryGetLocalPath() is not { } path) return null;
        Model.RequestedJpeg = result.SelectedFileType?.Name == jpegType.Name;

        if (System.IO.Path.GetDirectoryName(path) is { Length: > 0 } chosen && chosen != settings.LastExportFolder)
        {
            settings.LastExportFolder = chosen;
            try { shared.Save(); }
            catch (Exception ex) { AppLog.Error("Editor: letzter Exportordner konnte nicht gespeichert werden", ex); }
        }
        return path;
    }
}
