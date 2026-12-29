using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Spruce.Core.Settings;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Settings;

/// <summary>
/// The settings window: shortcuts, workspaces, appearance defaults and system integration. No OK/Cancel: every change
/// applies and is saved at once. Closing never exits the app.
/// </summary>
public partial class SettingsWindow : Window
{
    private static readonly WorkspaceWindowBounds DefaultBounds = new(160, 110, 800, 580);
    private static readonly string[] Pages = ["PageCapture", "PageWorkspaces", "PageAppearance", "PageSystem"];

    /// <summary>For the XAML loader only.</summary>
    public SettingsWindow()
    {
        AvaloniaXamlLoader.Load(this);
        var nav = this.FindControl<ListBox>("Nav")!;
        nav.SelectionChanged += (_, _) => ShowSection(nav.SelectedIndex);
        this.FindControl<Button>("CloseButton")!.Click += (_, _) => Close();
    }

    /// <param name="pickScreenColor">The eyedropper of the colour popup: a colour from the screen, null when cancelled.</param>
    public SettingsWindow(SettingsViewModel viewModel, Func<Task<string?>>? pickScreenColor) : this()
    {
        DataContext = viewModel;
        var bounds = viewModel.SavedBounds ?? DefaultBounds; // Wayland gives no say over the position
        Width = Math.Max(MinWidth, bounds.Width);
        Height = Math.Max(MinHeight, bounds.Height);

        AddHandler(ColorPickerButton.PickRequestedEvent, async (_, e) =>
        {
            e.Handled = true;
            if (pickScreenColor is null) return;
            try
            {
                if (await pickScreenColor() is { } hex) e.Apply(hex);
            }
            catch (Exception ex)
            {
                AppLog.Error("Farbe vom Bildschirm aufnehmen fehlgeschlagen", ex);
            }
        });

        // a waiting key field gets the press before any button does
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (!viewModel.IsRecording) return;
            e.Handled = true;
            _ = viewModel.KeyPressedAsync(e.Key, e.KeyModifiers);
        }, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) =>
        {
            // some systems report the Print key only when it is released
            if (!viewModel.IsRecording || e.Key != Key.Snapshot) return;
            e.Handled = true;
            _ = viewModel.KeyPressedAsync(e.Key, e.KeyModifiers);
        }, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => viewModel.CancelRecording();
        this.FindControl<ListBox>("Nav")!.SelectionChanged += (_, _) => viewModel.CancelRecording();

        // the system settings may have changed the keys meanwhile, the file manager may have added a workspace
        Activated += (_, _) =>
        {
            _ = viewModel.RefreshKeysAsync();
            viewModel.ReloadWorkspaces();
        };
        Closing += (_, _) =>
        {
            viewModel.CancelRecording();
            var normal = WindowState == WindowState.Normal;
            viewModel.RememberWindowBounds(new WorkspaceWindowBounds(
                bounds.Left, bounds.Top, normal ? Width : bounds.Width, normal ? Height : bounds.Height));
            viewModel.FlushSettings();
        };
    }

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public void RefreshKeys() => (DataContext as SettingsViewModel)?.RefreshHotkeys();

    /// <summary>Selects a section by its position in the navigation (0 = Aufnahme … 3 = System).</summary>
    public void ShowSection(int index)
    {
        if (index < 0 || index >= Pages.Length) return;
        this.FindControl<ListBox>("Nav")!.SelectedIndex = index;
        for (var i = 0; i < Pages.Length; i++) this.FindControl<ScrollViewer>(Pages[i])!.IsVisible = i == index;
    }
}
