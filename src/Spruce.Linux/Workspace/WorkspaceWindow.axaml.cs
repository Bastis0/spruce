using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spruce.Core.Settings;
using Spruce.Linux.Capture;
using Spruce.Linux.Settings;

namespace Spruce.Linux.Workspace;

/// <summary>The collection window: browse, copy, edit, rename and delete earlier captures. Closing it never exits the app.</summary>
public partial class WorkspaceWindow : Window
{
    private static readonly WorkspaceWindowBounds DefaultBounds = new(120, 90, 960, 640);

    private readonly WorkspaceViewModel viewModel;
    private readonly Func<CaptureSource, bool, Task<bool>>? startCapture;
    private readonly TileSelection selection;
    private readonly ScrollViewer scroll;
    private readonly ItemsControl tiles;
    private readonly TextBox search;
    private readonly Slider slider;
    private PointerPressedEventArgs? pressed;
    private Point pressedAt;
    private bool passQueued;
    private readonly ObservableCollection<TileRow> rows = [];
    private readonly HashSet<CaptureViewModel> withPicture = [];
    private CaptureViewModel? hovered;

    /// <summary>For the XAML loader only.</summary>
    public WorkspaceWindow()
    {
        AvaloniaXamlLoader.Load(this);
        (viewModel, startCapture, selection) = (null!, null, null!);
        scroll = this.FindControl<ScrollViewer>("Scroll")!;
        tiles = this.FindControl<ItemsControl>("Tiles")!;
        search = this.FindControl<TextBox>("SearchBox")!;
        slider = this.FindControl<Slider>("SizeSlider")!;
    }

    /// <param name="startCapture">Runs a capture; true when it produced a picture (saved or copied).</param>
    public WorkspaceWindow(WorkspaceViewModel viewModel, Func<CaptureSource, bool, Task<bool>>? startCapture) : this()
    {
        this.viewModel = viewModel;
        this.startCapture = startCapture;
        DataContext = viewModel;
        tiles.ItemsSource = rows;
        selection = new TileSelection(() => viewModel.Items);

        // Wayland gives no say over the position: only the size is remembered
        var bounds = viewModel.SavedBounds ?? DefaultBounds;
        Width = Math.Max(MinWidth, bounds.Width);
        Height = Math.Max(MinHeight, bounds.Height);

        slider.Value = viewModel.ThumbnailPixels;
        slider.ValueChanged += (_, e) => viewModel.ThumbnailPixels = (int)Math.Round(e.NewValue);
        foreach (var button in this.FindControl<StackPanel>("Presets")!.Children.OfType<Button>())
            button.Click += (_, _) => viewModel.SetPresetCommand.Execute(Enum.Parse<ThumbnailSize>((string)button.Tag!));
        ShowPreset();

        AddHandler(KeyDownEvent, OnWindowKey, RoutingStrategies.Tunnel);
        scroll.AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        scroll.AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        scroll.AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        scroll.DoubleTapped += OnDoubleTapped;
        scroll.ScrollChanged += (_, _) => QueuePass();
        scroll.SizeChanged += (_, _) =>
        {
            UpdateRows();
            QueuePass();
        };
        tiles.SizeChanged += (_, _) => QueuePass();
        AddHandler(LostFocusEvent, OnLostFocus, RoutingStrategies.Bubble);

        viewModel.CaptureRequested += OnCaptureRequested;
        viewModel.RenameStarted += FocusRenameBox;
        viewModel.Refreshed += OnRefreshed;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        WorkspaceEvents.Changed += OnWorkspaceChanged;
        SettingsEvents.ThumbnailSizeChanged += OnThumbnailSizeChanged;
        SettingsEvents.ActiveWorkspaceChanged += OnActiveWorkspaceChanged;
        Deactivated += (_, _) => LastDeactivatedUtc = DateTime.UtcNow;
        Activated += (_, _) =>
        {
            _ = viewModel.RefreshAsync();
            QueuePass();
        };
        Opened += (_, _) =>
        {
            _ = viewModel.RefreshAsync();
            scroll.Focus();
        };
        Closing += (_, _) => viewModel.RememberWindowBounds(new WorkspaceWindowBounds(
            bounds.Left, bounds.Top, WindowState == WindowState.Normal ? Width : bounds.Width, WindowState == WindowState.Normal ? Height : bounds.Height));
        Closed += (_, _) =>
        {
            Detach();
            viewModel.FlushSettings();
            ThumbnailLoader.Clear();
        };
    }

    /// <summary>When the window last lost the focus (UTC); a click on the tray icon always takes it away first.</summary>
    public DateTime? LastDeactivatedUtc { get; private set; }

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Unhooks from static and view-model events; safe to call more than once.</summary>
    public void Detach()
    {
        WorkspaceEvents.Changed -= OnWorkspaceChanged;
        SettingsEvents.ThumbnailSizeChanged -= OnThumbnailSizeChanged;
        SettingsEvents.ActiveWorkspaceChanged -= OnActiveWorkspaceChanged;
        viewModel.CaptureRequested -= OnCaptureRequested;
        viewModel.RenameStarted -= FocusRenameBox;
        viewModel.Refreshed -= OnRefreshed;
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnRefreshed()
    {
        UpdateRows();
        QueuePass();
    }

#if DEBUG
    /// <summary>A window that is never shown has no viewport: the debug render builds every line.</summary>
    internal void BuildAllRows() => tiles.ItemsPanel = new Avalonia.Controls.Templates.FuncTemplate<Panel?>(() => new StackPanel());
#endif

    /// <summary>Re-cuts the list into lines for the present width, replacing only the lines that changed.</summary>
    internal void UpdateRows()
    {
        var width = (scroll.Bounds.Width > 0 ? scroll.Bounds.Width : Width) - 16;
        var columns = Math.Max(1, (int)(width / (viewModel.ThumbWidth + 16))); // tile: picture, padding, border, margin
        var next = TileRows.Build(viewModel.Items, columns);
        for (var i = 0; i < next.Count; i++)
        {
            if (i == rows.Count) rows.Add(next[i]);
            else if (!rows[i].SameAs(next[i])) rows[i] = next[i];
        }
        while (rows.Count > next.Count) rows.RemoveAt(rows.Count - 1);
    }

    private void OnWorkspaceChanged() => Dispatcher.UIThread.Post(viewModel.NotifyCaptureAdded);

    private void OnThumbnailSizeChanged() => viewModel.AdoptThumbnailSizeFromSettings();

    private void OnActiveWorkspaceChanged(string name) => viewModel.FollowActiveWorkspace(name);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            // The question appears with the safe button focused, so a stray Enter can only cancel.
            case nameof(WorkspaceViewModel.ConfirmingDelete) when viewModel.ConfirmingDelete:
                Dispatcher.UIThread.Post(() => this.FindControl<Button>("CancelDeleteButton")!.Focus(), DispatcherPriority.Input);
                break;
            // Its buttons are gone with the question: the keyboard goes back to the list.
            case nameof(WorkspaceViewModel.ConfirmingDelete):
                Dispatcher.UIThread.Post(() =>
                {
                    var focused = FocusManager?.GetFocusedElement() as Visual;
                    if (focused is null || this.FindControl<StackPanel>("ConfirmBar")!.IsVisualAncestorOf(focused)) scroll.Focus();
                }, DispatcherPriority.Input);
                break;
            case nameof(WorkspaceViewModel.ThumbnailPixels):
                slider.Value = viewModel.ThumbnailPixels;
                ShowPreset();
                UpdateRows();
                QueuePass();
                break;
        }
    }

    private void ShowPreset()
    {
        foreach (var button in this.FindControl<StackPanel>("Presets")!.Children.OfType<Button>())
            button.Classes.Set("current", viewModel.ActivePreset?.ToString() == (string)button.Tag!);
    }

    /// <summary>
    /// Hide first so the window is not in the picture. After a capture it stays hidden (showing it again is up to the user);
    /// after a cancelled or failed one it comes back, so the user is not left without it.
    /// </summary>
    private async void OnCaptureRequested(CaptureSource source, bool openEditor)
    {
        if (startCapture is null) return;
        var captured = false;
        try
        {
            Hide();
            await Task.Delay(300); // give the desktop a moment to repaint without our window
            captured = await startCapture(source, openEditor);
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme aus dem Arbeitsbereich fehlgeschlagen", ex);
        }
        if (captured) return;
        try { Bring(); }
        catch (InvalidOperationException ex) { AppLog.Error("Arbeitsbereich konnte nicht wieder gezeigt werden", ex); } // closed meanwhile
    }

    // ---- keyboard ----------------------------------------------------------------------------------------

    private void OnWindowKey(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var focused = FocusManager?.GetFocusedElement() as Visual;

        if (ctrl && e.Key == Key.F)
        {
            search.Focus();
            search.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && viewModel.ConfirmingDelete)
        {
            viewModel.CancelDelete();
            scroll.Focus();
            e.Handled = true;
        }
        else if (ReferenceEquals(focused, search))
        {
            if (e.Key != Key.Escape) return;
            search.Text = "";
            scroll.Focus();
            e.Handled = true;
        }
        else if (focused is TextBox { DataContext: CaptureViewModel renamed } && e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            _ = FinishRenameAsync(renamed, commit: e.Key == Key.Enter);
        }
        // list shortcuts act only while the list has the focus, never on toolbar buttons or the status bar
        else if (focused is not TextBox && focused is not null && (ReferenceEquals(focused, scroll) || scroll.IsVisualAncestorOf(focused)))
        {
            // Enter never confirms a delete; only the "Löschen" button does
            if (viewModel.ConfirmingDelete && e.Key == Key.Enter) viewModel.CancelDelete();
            else if (!ListKey(e.Key, ctrl, shift)) return;
            e.Handled = true;
        }
    }

    private bool ListKey(Key key, bool ctrl, bool shift)
    {
        switch (key)
        {
            case Key.Enter: viewModel.EditCommand.Execute(null); break;
            case Key.C when ctrl: viewModel.CopyCommand.Execute(null); break;
            case Key.D when ctrl: viewModel.DuplicateCommand.Execute(null); break;
            case Key.A when ctrl: selection.SelectAll(); break;
            case Key.Delete: viewModel.DeleteCommand.Execute(null); break;
            case Key.F2: viewModel.RenameCommand.Execute(null); break;
            case Key.F5: viewModel.RefreshCommand.Execute(null); break;
            case Key.Left: Move(-1, 0, shift); break;
            case Key.Right: Move(1, 0, shift); break;
            case Key.Up: Move(0, -1, shift); break;
            case Key.Down: Move(0, 1, shift); break;
            case Key.Home: Show(selection.MoveTo(0, shift)); break;
            case Key.End: Show(selection.MoveTo(viewModel.Items.Count - 1, shift)); break;
            default: return false;
        }
        return true;
    }

    private void Move(int dx, int dy, bool shift)
    {
        var from = selection.CursorIndex;
        Show(from < 0 ? selection.MoveTo(selection.Place, shift: false) : selection.MoveTo(TileRows.Neighbour(rows, from, dx, dy), shift));
    }

    private void Show(CaptureViewModel? item)
    {
        if (item is null) return;
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Tiles.Contains(item))
            {
                tiles.ScrollIntoView(i);
                Dispatcher.UIThread.Post(() => TileControls().FirstOrDefault(t => t.DataContext == item)?.BringIntoView(),
                    DispatcherPriority.Background);
                return;
            }
    }

    private IEnumerable<Border> TileControls() => tiles.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("tile"));

    // ---- mouse: selection, double click, drag out --------------------------------------------------------

    private static (CaptureViewModel? Item, bool InTextBox) Hit(object? source)
    {
        for (var visual = source as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TextBox) return (null, true);
            if (visual is Border { DataContext: CaptureViewModel item } border && border.Classes.Contains("tile")) return (item, false);
        }
        return (null, false);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        pressed = null;
        var (item, inTextBox) = Hit(e.Source);
        if (inTextBox || item is null) return;
        scroll.Focus();
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsRightButtonPressed) selection.RightPress(item);
        else if (point.Properties.IsLeftButtonPressed)
        {
            pressed = e;
            pressedAt = point.Position;
            selection.Press(item, e.KeyModifiers.HasFlag(KeyModifiers.Control), e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        pressed = null;
        selection.Release();
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (Hit(e.Source).Item is { } over && over != hovered)
        {
            hovered = over;
            _ = over.LoadSizeAsync(); // for the tooltip
        }
        if (pressed is not { } start || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var now = e.GetPosition(this);
        if (Math.Abs(now.X - pressedAt.X) < 5 && Math.Abs(now.Y - pressedAt.Y) < 5) return;
        pressed = null;
        selection.DragStarted();
        _ = DragOutAsync(start);
    }

    private async Task DragOutAsync(PointerPressedEventArgs start)
    {
        try
        {
            var data = new DataTransfer();
            foreach (var path in viewModel.SelectedItems().Select(i => i.ImagePath).Where(File.Exists))
                if (await StorageProvider.TryGetFileFromPathAsync(path) is { } file) data.Add(DataTransferItem.CreateFile(file));
            if (data.Items.Count > 0) await DragDrop.DoDragDropAsync(start, data, DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            AppLog.Error("Ziehen fehlgeschlagen", ex);
            viewModel.ShowMessage("Ziehen fehlgeschlagen (siehe spruce.log).");
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Hit(e.Source).Item is null) return;
        viewModel.EditCommand.Execute(null);
        e.Handled = true;
    }

    // ---- inline rename -----------------------------------------------------------------------------------

    /// <summary>The box only becomes visible with the next layout pass.</summary>
    internal void FocusRenameBox() => Dispatcher.UIThread.Post(() =>
    {
        var box = tiles.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.DataContext is CaptureViewModel { IsRenaming: true });
        box?.Focus();
        box?.SelectAll();
    }, DispatcherPriority.Background);

    private async Task FinishRenameAsync(CaptureViewModel item, bool commit)
    {
        if (commit && !await viewModel.CommitRenameAsync(item)) return; // the message says why; the box stays
        if (!commit) viewModel.CancelRename(item);
        scroll.Focus();
    }

    private async void OnLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox { DataContext: CaptureViewModel { IsRenaming: true, IsBusy: false } item }) return;
        if (!await viewModel.CommitRenameAsync(item)) viewModel.CancelRename(item);
    }

    // ---- tooltips and lazy thumbnails --------------------------------------------------------------------

    private void QueuePass()
    {
        if (passQueued) return;
        passQueued = true;
        Dispatcher.UIThread.Post(RunVisibilityPass, DispatcherPriority.Background);
    }

    /// <summary>Tiles near the viewport load their picture (nearest first); all others give it back.</summary>
    private void RunVisibilityPass()
    {
        passQueued = false;
        var height = scroll.Bounds.Height;
        if (height <= 0) return;

        var near = new List<(double Top, CaptureViewModel Item)>();
        var keep = new HashSet<CaptureViewModel>();
        foreach (var tile in TileControls())
        {
            if (tile.DataContext is not CaptureViewModel item || tile.TranslatePoint(default, scroll) is not { } top) continue;
            var bottom = top.Y + tile.Bounds.Height;
            if (bottom > -height * 0.5 && top.Y < height * 1.5) near.Add((top.Y, item));
            if (bottom > -height * 2 && top.Y < height * 3) keep.Add(item);
        }
        foreach (var gone in withPicture.Where(i => !keep.Contains(i)).ToList())
        {
            gone.ReleaseThumbnail();
            withPicture.Remove(gone);
        }
        foreach (var (_, item) in near.OrderBy(n => Math.Abs(n.Top)))
        {
            withPicture.Add(item);
            _ = item.RequestThumbnailAsync();
        }
    }
}
