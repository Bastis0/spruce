using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Spruce.App.Editor;
using Spruce.App.Windowing;
using Spruce.Core.Settings;

namespace Spruce.App.Settings;

/// <summary>
/// The settings window: hotkeys, workspaces, appearance defaults and system integration. No OK/Cancel: every change applies and is
/// saved at once. Closing never exits the app and always hands the hotkeys back.
/// </summary>
public partial class SettingsWindow : Window
{
    private static readonly WorkspaceWindowBounds DefaultBounds = new(160, 110, 800, 580);

    private readonly SettingsViewModel viewModel;
    public SettingsWindow(SettingsViewModel viewModel)
    {
        this.viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        WindowPlacement.Restore(this, viewModel.SavedBounds ?? DefaultBounds);

        AddHandler(HotkeyBox.RecordingChangedEvent, new RoutedEventHandler(OnRecordingChanged));
        AddHandler(HotkeyBox.RecordedEvent, new EventHandler<HotkeyRecordedEventArgs>(OnHotkeyRecorded));
        AddHandler(ColorPickerButton.PickRequestedEvent, new EventHandler<PickColorEventArgs>(OnPickColorRequested));

        Closing += (_, _) =>
        {
            // A box that still records must give the hotkeys back before the window goes.
            if (Keyboard.FocusedElement is HotkeyBox box) box.CancelRecording();
            viewModel.SetRecording(false);
            if (WindowPlacement.Capture(this) is { } bounds) viewModel.RememberWindowBounds(bounds);
            viewModel.FlushSettings();
        };
        Closed += (_, _) => viewModel.SetRecording(false);
    }

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Selects a section by its position in the navigation (0 = Aufnahme … 3 = System).</summary>
    public void ShowSection(int index) => Nav.SelectedIndex = Math.Clamp(index, 0, 3);

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PageCapture is null) return; // fired while the tree is still being built
        PageCapture.Visibility = Nav.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageWorkspaces.Visibility = Nav.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = Nav.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageSystem.Visibility = Nav.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OnRecordingChanged(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is HotkeyBox box) viewModel.SetRecording(box.IsRecording);
    }

    private void OnHotkeyRecorded(object? sender, HotkeyRecordedEventArgs e)
    {
        if (e.OriginalSource is HotkeyBox { DataContext: HotkeyRowViewModel row })
            e.Accepted = viewModel.AssignHotkey(row, e.Hotkey) is null;
    }

    /// <summary>The eyedropper of the colour popup: pick a colour from the screen (there is no canvas here).</summary>
    private void OnPickColorRequested(object? sender, PickColorEventArgs e)
    {
        e.Handled = true;
        try
        {
            if (ColorPickerOverlay.PickFromScreen() is { } hex) e.Apply(hex);
        }
        catch (Exception ex)
        {
            AppLog.Error("Farbe vom Bildschirm aufnehmen fehlgeschlagen", ex);
        }
    }
}
