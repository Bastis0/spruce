using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Spruce.App.Capture;
using Spruce.App.Settings;
using Spruce.App.Windowing;
using Spruce.Core.Settings;

namespace Spruce.App.Workspace;

/// <summary>The collection window: browse, copy, edit, rename and delete earlier captures. Closing it never exits the app.</summary>
public partial class WorkspaceWindow : Window
{
    private static readonly WorkspaceWindowBounds DefaultBounds = new(120, 90, 960, 640);

    private readonly WorkspaceViewModel viewModel;
    private readonly Func<CaptureSource, bool, Task<bool>>? startCapture;
    private readonly HashSet<FrameworkElement> tiles = [];
    private bool passQueued;
    private Point dragStart;
    private bool dragArmed;
    private CaptureViewModel? collapseOnRelease;

    /// <param name="startCapture">Runs a capture; true when it produced a picture (saved or copied).</param>
    public WorkspaceWindow(WorkspaceViewModel viewModel, Func<CaptureSource, bool, Task<bool>>? startCapture)
    {
        this.viewModel = viewModel;
        this.startCapture = startCapture;
        DataContext = viewModel;
        InitializeComponent();

        WindowPlacement.Restore(this, viewModel.SavedBounds ?? DefaultBounds);

        viewModel.CaptureRequested += OnCaptureRequested;
        viewModel.Refreshed += QueuePass;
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
        Loaded += (_, _) =>
        {
            _ = viewModel.RefreshAsync();
            Tiles.Focus();
        };
        Closing += (_, _) => SaveBounds();
        Closed += (_, _) =>
        {
            Detach();
            viewModel.FlushSettings();
            ThumbnailLoader.Clear();
        };
    }

    /// <summary>Unhooks from static and view-model events; safe to call more than once (also when Show() failed).</summary>
    public void Detach()
    {
        WorkspaceEvents.Changed -= OnWorkspaceChanged;
        SettingsEvents.ThumbnailSizeChanged -= OnThumbnailSizeChanged;
        SettingsEvents.ActiveWorkspaceChanged -= OnActiveWorkspaceChanged;
        viewModel.CaptureRequested -= OnCaptureRequested;
        viewModel.Refreshed -= QueuePass;
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // The question appears with the safe button focused, so a stray Enter can only cancel.
        if (e.PropertyName == nameof(WorkspaceViewModel.ConfirmingDelete) && viewModel.ConfirmingDelete)
            Dispatcher.BeginInvoke(() => CancelDeleteButton.Focus(), System.Windows.Threading.DispatcherPriority.Input);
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

    private void OnWorkspaceChanged() => viewModel.NotifyCaptureAdded();

    private void OnThumbnailSizeChanged() => viewModel.AdoptThumbnailSizeFromSettings();

    private void OnActiveWorkspaceChanged(string name) => viewModel.FollowActiveWorkspace(name);

    /// <summary>
    /// Hide first so the window is not in the picture. After a capture it stays hidden (showing it again is up to the user:
    /// tray icon or hotkey); after a cancelled or failed one it comes back, so the user is not left without it.
    /// </summary>
    private async void OnCaptureRequested(CaptureSource source, bool openEditor)
    {
        if (startCapture is null) return;
        var captured = false;
        try
        {
            Hide();
            await Task.Delay(250); // give the desktop a moment to repaint without our window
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

    // ---- window position ---------------------------------------------------------------------------------

    private void SaveBounds()
    {
        if (WindowPlacement.Capture(this) is { } bounds) viewModel.RememberWindowBounds(bounds);
    }

    // ---- toolbar -----------------------------------------------------------------------------------------

    private void NewCaptureButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = (ContextMenu)FindResource("NewCaptureMenu");
        menu.DataContext = viewModel;
        menu.PlacementTarget = NewCaptureButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    // ---- keyboard ----------------------------------------------------------------------------------------

    /// <summary>Window level: only Ctrl+F (search) and Esc in the search box. Everything else belongs to the focused control.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && ReferenceEquals(Keyboard.FocusedElement, SearchBox))
        {
            SearchBox.Clear();
            Tiles.Focus();
            e.Handled = true;
        }
    }

    /// <summary>List shortcuts act only while the list itself has focus, never on toolbar buttons or the status bar.</summary>
    private void Tiles_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindAncestor<System.Windows.Controls.TextBox>(source) is not null) return; // rename box
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;

        if (viewModel.ConfirmingDelete && e.Key is Key.Enter or Key.Escape)
        {
            viewModel.CancelDelete(); // Enter never confirms a delete; only the "Löschen" button does
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Enter: viewModel.EditCommand.Execute(null); break;
            case Key.C when ctrl: viewModel.CopyCommand.Execute(null); break;
            case Key.D when ctrl: viewModel.DuplicateCommand.Execute(null); break;
            case Key.Delete: viewModel.DeleteCommand.Execute(null); break;
            case Key.F2: viewModel.RenameCommand.Execute(null); break;
            case Key.F5: viewModel.RefreshCommand.Execute(null); break;
            default: return;
        }
        e.Handled = true;
    }

    private void ConfirmBar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        viewModel.CancelDelete();
        Tiles.Focus();
        e.Handled = true;
    }

    // ---- mouse: selection, double click, drag out --------------------------------------------------------

    private void Tiles_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragArmed = false;
        collapseOnRelease = null;
        if (e.OriginalSource is not DependencyObject source || FindAncestor<System.Windows.Controls.TextBox>(source) is not null) return;
        if (FindAncestor<ListBoxItem>(source) is not { DataContext: CaptureViewModel item } container) return;

        dragStart = e.GetPosition(Tiles);
        dragArmed = true;

        // Pressing an already selected tile of a multi selection must not collapse it: the user may want to drag them all.
        var modifiers = Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift);
        if (e.ClickCount == 1 && modifiers == ModifierKeys.None && item.IsSelected && viewModel.SelectedItems().Count > 1)
        {
            collapseOnRelease = item;
            container.Focus();
            e.Handled = true;
        }
    }

    private void Tiles_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        dragArmed = false;
        if (collapseOnRelease is { } keep)
        {
            foreach (var other in viewModel.SelectedItems().Where(i => !ReferenceEquals(i, keep))) other.IsSelected = false;
            collapseOnRelease = null;
        }
    }

    private void Tiles_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindAncestor<ListBoxItem>(source) is not { DataContext: CaptureViewModel item }) return;
        if (item.IsSelected) return;
        foreach (var other in viewModel.SelectedItems()) other.IsSelected = false;
        item.IsSelected = true;
    }

    private void Tiles_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!dragArmed || e.LeftButton != MouseButtonState.Pressed) return;
        var now = e.GetPosition(Tiles);
        if (Math.Abs(now.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(now.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        dragArmed = false;
        collapseOnRelease = null;
        var paths = viewModel.SelectedItems().Select(i => i.ImagePath).Where(System.IO.File.Exists).ToArray();
        if (paths.Length == 0) return;
        try
        {
            DragDrop.DoDragDrop(Tiles, new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            AppLog.Error("Ziehen fehlgeschlagen", ex);
            viewModel.ShowMessage("Ziehen fehlgeschlagen (siehe spruce.log).");
        }
    }

    private void Tiles_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindAncestor<System.Windows.Controls.TextBox>(source) is not null) return;
        if (FindAncestor<ListBoxItem>(source) is null) return;
        viewModel.EditCommand.Execute(null);
        e.Handled = true;
    }

    // ---- inline rename -----------------------------------------------------------------------------------

    private void RenameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not System.Windows.Controls.TextBox box || e.NewValue is not true) return;
        Dispatcher.BeginInvoke(() =>
        {
            box.Focus();
            box.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private async void RenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: CaptureViewModel item }) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (await viewModel.CommitRenameAsync(item)) Tiles.Focus();
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.CancelRename(item);
            Tiles.Focus();
            e.Handled = true;
        }
    }

    private async void RenameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: CaptureViewModel { IsRenaming: true, IsBusy: false } item }) return;
        if (!await viewModel.CommitRenameAsync(item)) viewModel.CancelRename(item);
    }

    private void Tile_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CaptureViewModel item }) _ = item.LoadSizeAsync();
    }

    // ---- lazy thumbnails ---------------------------------------------------------------------------------

    private void Tile_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement tile) return;
        tiles.Add(tile);
        QueuePass();
    }

    private void Tile_Unloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement tile) return;
        tiles.Remove(tile);
        (tile.DataContext as CaptureViewModel)?.ReleaseThumbnail();
    }

    private void Tiles_ScrollChanged(object sender, ScrollChangedEventArgs e) => QueuePass();

    private void Tiles_SizeChanged(object sender, SizeChangedEventArgs e) => QueuePass();

    private void QueuePass()
    {
        if (passQueued) return;
        passQueued = true;
        Dispatcher.BeginInvoke(RunVisibilityPass, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Tiles near the viewport load their picture (nearest first); tiles far away give it back.</summary>
    private void RunVisibilityPass()
    {
        passQueued = false;
        var height = Tiles.ActualHeight;
        if (height <= 0) return;

        var near = new List<(double Top, CaptureViewModel Item)>();
        foreach (var tile in tiles)
        {
            if (tile.DataContext is not CaptureViewModel item) continue;
            Rect bounds;
            try
            {
                bounds = tile.TransformToAncestor(Tiles).TransformBounds(new Rect(0, 0, tile.ActualWidth, tile.ActualHeight));
            }
            catch (InvalidOperationException)
            {
                continue; // not (yet) connected to the list
            }
            if (bounds.Bottom > -height * 0.5 && bounds.Top < height * 1.5) near.Add((bounds.Top, item));
            else if (bounds.Bottom < -height * 2 || bounds.Top > height * 3) item.ReleaseThumbnail();
        }
        foreach (var (_, item) in near.OrderBy(n => Math.Abs(n.Top)))
            _ = item.RequestThumbnailAsync();
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d is not null)
        {
            if (d is T match) return match;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }
}

/// <summary>True when the preset belonging to a size button is the one the slider currently sits on.</summary>
public sealed class PresetActiveConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length == 2 && values[0] is ThumbnailSize active && values[1] is ThumbnailSize own && active == own;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InvertedBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
