using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Spruce.App.Windowing;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Editor;

/// <summary>
/// The editor: tool bar, canvas, property bar and status line for one capture. One window per capture id; several
/// different captures can be open at once. Closing with unsaved changes asks inline (see the bar below the tool bar).
/// </summary>
public partial class EditorWindow : Window
{
    private static readonly WorkspaceWindowBounds DefaultBounds = new(100, 70, 1100, 720);
    private static readonly Dictionary<string, EditorWindow> OpenWindows = new(StringComparer.OrdinalIgnoreCase);

    private readonly EditorViewModel viewModel;
    private readonly AppSettings settings;
    private readonly Action saveSettings;
    private readonly TextEditOverlay textEditor;
    private bool forceClose;

    private EditorWindow(EditorViewModel viewModel, AppSettings settings, Action saveSettings, int cascade)
    {
        this.viewModel = viewModel;
        this.settings = settings;
        this.saveSettings = saveSettings;
        viewModel.Grid = GridOptions.Get(settings, saveSettings);
        DataContext = viewModel;
        InitializeComponent();
        Title = viewModel.Title;
        Canvas.Attach(viewModel, Scroller);
        textEditor = new TextEditOverlay(viewModel, Canvas, OverlayLayer);

        var wanted = settings.EditorWindowBounds ?? DefaultBounds;
        if (cascade > 0) wanted = wanted with { Left = wanted.Left + 28 * cascade, Top = wanted.Top + 28 * cascade };
        WindowPlacement.Restore(this, wanted);

        viewModel.CloseRequested += OnCloseRequested;
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            viewModel.CloseRequested -= OnCloseRequested;
            Canvas.Detach();
            viewModel.Dispose();
            SessionDefaults.Flush();
            GridOptions.FlushShared();
        };
        Loaded += (_, _) => Canvas.Focus();
        viewModel.FlushPendingInput = FlushPendingInput;
        viewModel.RequestSavePath = AskSavePath;
        // the tool buttons cannot take the focus, so WPF would not select them on click — select the tool ourselves;
        // re-clicking the active tool still cancels crop or colour-picker mode
        ToolListClicks.Attach(ToolList, item =>
        {
            viewModel.CanvasMode?.Cancel();
            if (item is Tools.ITool tool) viewModel.ActiveTool = tool;
        });
        AddHandler(ColorPickerButton.PickRequestedEvent, new EventHandler<PickColorEventArgs>(OnPickColorRequested));
        viewModel.PropertyChanged += (_, e) =>
        {
            // a crop frame or the colour picker needs the keys, which only reach the window while it has the focus inside
            if (e.PropertyName == nameof(EditorViewModel.CanvasMode) && viewModel.CanvasMode is not null && !Canvas.IsKeyboardFocusWithin) Canvas.Focus();
        };
        Deactivated += (_, _) => Canvas.CancelInput();
        Canvas.LostKeyboardFocus += (_, _) => Canvas.CancelInput();
    }

    /// <summary>A click anywhere outside the text editor (also on the toolbar and the property bar) finishes the text first.</summary>
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        if (textEditor.IsOpen && !textEditor.Contains(e.OriginalSource as DependencyObject)) textEditor.Commit();
        base.OnPreviewMouseDown(e);
    }

    /// <summary>Half-typed input (text editor, hex colour, zoom box) only reaches the model on LostFocus; push it before saving.</summary>
    private void FlushPendingInput()
    {
        textEditor.Commit();
        if (Keyboard.FocusedElement is TextBox box) box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }

    /// <summary>Opens the editor for a capture, or brings the already open window of that capture to the front. <paramref name="note"/> goes to the status line of a newly opened window. Never throws.</summary>
    public static void Open(string workspace, string id, string? note = null)
    {
        try
        {
            var key = WindowKey(workspace, id);
            if (OpenWindows.TryGetValue(key, out var open))
            {
                open.Bring();
                return;
            }

            var settings = AppServices.Settings;
            var window = Create(AppServices.Layout, settings, () => AppServices.SettingsStore.Save(settings), workspace, id, OpenWindows.Count);
            if (note is not null && !window.viewModel.IsReadOnly) window.viewModel.StatusMessage = note; // a read-only reason keeps its place
            OpenWindows[key] = window;
            window.Closed += (_, _) => OpenWindows.Remove(key);
            window.Show();
            window.Activate();
        }
        catch (Exception ex)
        {
            AppLog.Error($"Editor konnte {id} nicht öffnen", ex);
            EditorLauncher.Notify?.Invoke("Der Editor konnte nicht geöffnet werden – Details in spruce.log");
        }
    }

    /// <summary>True while an editor window for that capture exists (shown or minimised).</summary>
    public static bool IsOpen(string workspace, string id) => OpenWindows.ContainsKey(WindowKey(workspace, id));

    private static string WindowKey(string workspace, string id) => $"{workspace}\n{id}";

    /// <summary>Loads the capture and builds the window without showing it.</summary>
    internal static EditorWindow Create(PathLayout layout, AppSettings settings, Action saveSettings, string workspace, string id, int cascade = 0) =>
        new(EditorViewModel.Load(layout, workspace, id, SessionDefaults.Get(settings, saveSettings, layout.ToolDefaultsFile)), settings, saveSettings, cascade);

    internal EditorViewModel ViewModel => viewModel;

    internal CanvasView Surface => Canvas;

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Canvas.Focus();
    }

    // ---- window position ----------------------------------------------------------------------------------

    private void SaveBounds()
    {
        if (WindowPlacement.Capture(this) is not { } bounds) return;
        settings.EditorWindowBounds = bounds;
        try
        {
            saveSettings();
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Fenstergröße konnte nicht gespeichert werden", ex);
        }
    }

    // ---- closing ------------------------------------------------------------------------------------------

    private void OnCloseRequested()
    {
        forceClose = true; // Übernehmen has saved already
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!forceClose) FlushPendingInput(); // typed text and half-entered values count as changes before we ask
        if (!forceClose && viewModel.IsDirty)
        {
            e.Cancel = true;
            CloseBar.Visibility = Visibility.Visible;
            return;
        }
        SaveBounds();
    }

    /// <summary>
    /// For leaving the app: true when no editor holds unsaved changes. Otherwise the first such window is brought to the
    /// front with its inline question showing, and the caller must not exit.
    /// </summary>
    public static bool TryCloseAll()
    {
        foreach (var window in OpenWindows.Values) window.FlushPendingInput();
        var dirty = OpenWindows.Values.FirstOrDefault(w => w.viewModel.IsDirty);
        if (dirty is null) return true;
        dirty.Bring();
        dirty.CloseBar.Visibility = Visibility.Visible;
        return false;
    }

    private void CloseSave_Click(object sender, RoutedEventArgs e)
    {
        if (!viewModel.Save()) return; // the reason is in the status line; the bar stays
        forceClose = true;
        Close();
    }

    private void CloseDiscard_Click(object sender, RoutedEventArgs e)
    {
        forceClose = true;
        Close();
    }

    private void CloseCancel_Click(object sender, RoutedEventArgs e)
    {
        CloseBar.Visibility = Visibility.Collapsed;
        Canvas.Focus();
    }

    // ---- keyboard -----------------------------------------------------------------------------------------

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        var typing = Keyboard.FocusedElement is TextBox;
        var command = EditorShortcuts.Find(Keyboard.Modifiers, key);

        // these work even while a text box has the focus
        if (command is { } early && EditorShortcuts.WorksWhileTyping(early))
        {
            if (early == EditorCommand.Commit && textEditor.IsOpen) return; // Ctrl+Enter finishes the text, it does not close the editor
            Run(early);
            e.Handled = true;
            return;
        }
        if (typing) return;

        // crop frame / colour picker: Enter, Esc and the arrow keys belong to the mode; plain keys must not switch tools meanwhile
        if (!ctrl && key != Key.Space && viewModel.CanvasMode is { } mode)
        {
            mode.OnKeyDown(key, Keyboard.Modifiers);
            e.Handled = true;
            return;
        }

        if (command is { } other)
        {
            Run(other);
            e.Handled = true;
            return;
        }
        if (ctrl) return; // any other Ctrl combination is not the editor's

        switch (key)
        {
            case Key.Delete:
                viewModel.DeleteSelection();
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when viewModel.SelectedIds.Count > 0:
                var step = shift ? 10 : 1;
                viewModel.Nudge(key == Key.Left ? -step : key == Key.Right ? step : 0, key == Key.Up ? -step : key == Key.Down ? step : 0);
                break;
            case Key.Escape:
                OnEscape();
                break;
            case Key.Space:
                Canvas.SpaceHeld = true;
                break;
            default:
                if (!TrySelectToolByShortcut(key) && !TryImageShortcut(key)) return;
                break;
        }
        e.Handled = true;
    }

    /// <summary>Carries out a command from <see cref="EditorShortcuts"/>.</summary>
    private void Run(EditorCommand command)
    {
        switch (command)
        {
            case EditorCommand.Commit: viewModel.Commit(); break;
            case EditorCommand.Save: viewModel.Save(); break;
            case EditorCommand.SaveAs: viewModel.SaveAs(); break;
            case EditorCommand.Undo: viewModel.Undo(); break;
            case EditorCommand.Redo: viewModel.Redo(); break;
            case EditorCommand.Copy: viewModel.CopyToClipboard(); break;
            case EditorCommand.Duplicate: viewModel.DuplicateSelection(); break;
            case EditorCommand.BringToFront: viewModel.BringToFrontCommand.Execute(null); break;
            case EditorCommand.BringForward: viewModel.BringForwardCommand.Execute(null); break;
            case EditorCommand.SendToBack: viewModel.SendToBackCommand.Execute(null); break;
            case EditorCommand.SendBackward: viewModel.SendBackwardCommand.Execute(null); break;
            case EditorCommand.SelectAll: viewModel.SelectAll(); break;
            case EditorCommand.FitToWindow: Canvas.FitToWindow(capped: false); break;
            case EditorCommand.ActualSize: Canvas.ZoomToActualSize(); break;
            case EditorCommand.ZoomIn: Canvas.ZoomIn(); break;
            case EditorCommand.ZoomOut: Canvas.ZoomOut(); break;
            case EditorCommand.StepEarlier: viewModel.MoveSelectedStep(-1); break;
            case EditorCommand.StepLater: viewModel.MoveSelectedStep(+1); break;
            case EditorCommand.ToggleGrid: viewModel.Grid.Visible = !viewModel.Grid.Visible; break;
        }
    }

    /// <summary>Single letters pick a tool (V Auswahl, A Pfeil, ...), but never while the pointer is mid-gesture or Alt is held.</summary>
    private bool TrySelectToolByShortcut(Key key)
    {
        if (Canvas.IsToolGestureActive || (Keyboard.Modifiers & ModifierKeys.Alt) != 0) return false;
        var tool = viewModel.Tools.FirstOrDefault(t => t.Shortcut == key);
        if (tool is null) return false;
        viewModel.ActiveTool = tool;
        return true;
    }

    /// <summary>C crops, G toggles the effects panel, I picks a colour from the picture; same guards as the tool letters.</summary>
    private bool TryImageShortcut(Key key)
    {
        if (Canvas.IsToolGestureActive || (Keyboard.Modifiers & ModifierKeys.Alt) != 0) return false;
        switch (key)
        {
            case Key.C: viewModel.BeginCrop(); return true;
            case Key.G: viewModel.EffectsPanel.IsOpen = !viewModel.EffectsPanel.IsOpen; return true;
            case Key.I:
                if (viewModel.IsReadOnly) return false;
                viewModel.PickColorCommand.Execute(null);
                return true;
            default: return false;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        // A tap of Alt (it suspends grid snapping) would otherwise put the window into system-menu mode and swallow the next key.
        if (e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt)
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Space && Canvas.SpaceHeld)
        {
            Canvas.SpaceHeld = false;
            e.Handled = true;
        }
    }

    /// <summary>
    /// Esc, one step at a time: abandon a drag in progress, dismiss the question bar, return from a drawing tool to the
    /// selection tool, clear the selection; the next one asks to close (inline, only when something is unsaved).
    /// </summary>
    private void OnEscape()
    {
        if (Canvas.CancelToolGesture()) return;
        if (CloseBar.Visibility == Visibility.Visible) CloseBar.Visibility = Visibility.Collapsed;
        else if (viewModel.ActiveTool.Id != EditorViewModel.SelectToolId) viewModel.ActivateSelectTool();
        else if (viewModel.SelectedIds.Count > 0) viewModel.ClearSelection();
        else Close();
    }

    // ---- image operations ---------------------------------------------------------------------------------

    private void ImageMenu_Click(object sender, RoutedEventArgs e)
    {
        var menu = (ContextMenu)FindResource("ImageMenu");
        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private long gridPopupClosedTick;

    /// <summary>Opens the grid drop-down. A click on the arrow while it is open first closes it (clicking outside), so that same click must not reopen it.</summary>
    private void GridMenu_Click(object sender, RoutedEventArgs e)
    {
        if (Environment.TickCount64 - gridPopupClosedTick < 250) return;
        GridPopup.IsOpen = true;
    }

    private void GridPopup_Closed(object? sender, EventArgs e)
    {
        gridPopupClosedTick = Environment.TickCount64;
        Canvas.Focus();
    }

    private void CropConfirm_Click(object sender, RoutedEventArgs e)
    {
        (viewModel.CanvasMode as CropMode)?.Confirm();
        Canvas.Focus();
    }

    private void CropCancel_Click(object sender, RoutedEventArgs e)
    {
        viewModel.CanvasMode?.Cancel();
        Canvas.Focus();
    }

    private void CropReset_Click(object sender, RoutedEventArgs e)
    {
        viewModel.ResetCrop();
        Canvas.Focus();
    }

    /// <summary>The eyedropper next to a swatch: pick from the canvas, the colour goes to that swatch.</summary>
    private void OnPickColorRequested(object? sender, PickColorEventArgs e)
    {
        e.Handled = true;
        viewModel.BeginEyedropper(e.Apply);
    }

    /// <summary>The system save dialog of "Speichern unter …": PNG or JPEG, starting in the last export folder (else Pictures).</summary>
    private string? AskSavePath(string suggestedName)
    {
        var folder = settings.LastExportFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Bild speichern unter",
            FileName = suggestedName,
            InitialDirectory = folder,
            Filter = "PNG-Bild (*.png)|*.png|JPEG-Bild (*.jpg;*.jpeg)|*.jpg;*.jpeg",
            FilterIndex = 1,
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != true) return null;

        try
        {
            if (Path.GetDirectoryName(dialog.FileName) is { Length: > 0 } chosen && chosen != settings.LastExportFolder)
            {
                settings.LastExportFolder = chosen;
                saveSettings();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: letzter Exportordner konnte nicht gespeichert werden", ex);
        }
        return dialog.FileName;
    }

    private void ZoomBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return)) return;
        Keyboard.ClearFocus();
        Canvas.Focus();
        e.Handled = true;
    }
}

/// <summary>The icon path data a tool declares to a frozen geometry.</summary>
public sealed class ToolIconConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var geometry = Geometry.Parse((string)value);
        geometry.Freeze();
        return geometry;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
