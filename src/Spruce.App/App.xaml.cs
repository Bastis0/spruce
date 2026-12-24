using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Spruce.App.Capture;
using Spruce.App.Editor;
using Spruce.App.Hotkeys;
using Spruce.App.Info;
using Spruce.App.Settings;
using Spruce.App.Tray;
using Spruce.App.Workspace;
using Spruce.Core.Settings;

namespace Spruce.App;

public partial class App : Application
{
    /// <summary>Gap between the collection window and the screen corner when it opens at the tray icon.</summary>
    private const int TrayMarginDip = 8;

    private TrayIcon? tray;
    private ToastNotifier? notifier;
    private HotkeyService? hotkeys;
    private CaptureFlow? captureFlow;
    private WorkspaceWindow? workspaceWindow;
    private SettingsWindow? settingsWindow;
    private InfoWindow? infoWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => AppLog.Error("Unbehandelter Fehler", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Unbeobachteter Fehler in einer Aufgabe", args.Exception);
            args.SetObserved();
        };

#if DEBUG
        if (e.Args.Length == 1 && e.Args[0] == "--debug-hotkeys")
        {
            DebugHotkeys();
            return;
        }
        if (e.Args.Length == 3 && e.Args[0] == "--debug-make-icon")
        {
            try
            {
                Spruce.App.Assets.IconGenerator.Run(e.Args[1], e.Args[2]);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                AppLog.Error("--debug-make-icon fehlgeschlagen", ex);
                Shutdown(1);
            }
            return;
        }
        if (e.Args.Length is 2 or 3 && e.Args[0] == "--debug-render-editor")
        {
            // optional third argument: monitor scaling to emulate, e.g. 1.5
            var scale = e.Args.Length == 3 && double.TryParse(e.Args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0 ? s : 1;
            EditorDebugRender.Start(e.Args[1], EditorDebugRender.Variant.Plain, scale);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-editor-effects")
        {
            EditorDebugRender.Start(e.Args[1], EditorDebugRender.Variant.Effects);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-editor-step")
        {
            EditorDebugRender.Start(e.Args[1], EditorDebugRender.Variant.StepSelected);
            return;
        }
        if (e.Args.Length is 2 or 3 && e.Args[0] == "--debug-render-editor-grid")
        {
            // optional third argument: window width, to check the toolbar at the minimum width
            var width = e.Args.Length == 3 && int.TryParse(e.Args[2], out var w) && w > 0 ? w : 1100;
            EditorDebugRender.Start(e.Args[1], EditorDebugRender.Variant.Grid, 1, width);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-editor-text")
        {
            EditorDebugRender.Start(e.Args[1], EditorDebugRender.Variant.TextSelected);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-toast")
        {
            try
            {
                ToastDebugRender.Run(e.Args[1]);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                AppLog.Error("--debug-render-toast fehlgeschlagen", ex);
                Shutdown(1);
            }
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-workspace")
        {
            DebugRenderWorkspace(e.Args[1]);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-settings")
        {
            DebugRenderSettings(e.Args[1]);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--debug-render-info")
        {
            DebugRenderInfo(e.Args[1]);
            return;
        }
#endif

        if (!SingleInstance.TryAcquire(out _))
        {
            SingleInstance.Signal(string.Join('\n', e.Args));
            Shutdown();
            return;
        }

        try
        {
            AppServices.Initialize();
            tray = new TrayIcon();
            notifier = new ToastNotifier();
            EditorLauncher.Open = EditorWindow.Open;
            EditorLauncher.IsOpen = EditorWindow.IsOpen;
            EditorLauncher.Notify = notifier.ShowError;
            EditorLauncher.PickScreenColor = () => PickScreenColor(preDelayMs: 250); // the editor menu is closing
            tray.ExitRequested += ExitApp;

            captureFlow = new CaptureFlow(tray, notifier);
            SingleInstance.MessageReceived += _ => OpenWorkspace(); // a second start shows the running instance (spec 8)
            tray.CaptureQuickRequested += () => RunFromTray(openEditor: false);
            tray.CaptureEditRequested += () => RunFromTray(openEditor: true);
            tray.OpenWorkspaceRequested += () => OpenWorkspace(atTray: true); // menu entry: the collection opens right at the icon
            tray.IconClicked += ToggleWorkspaceFromIcon; // left click: open at the icon, the next click closes it again
            tray.OpenSettingsRequested += OpenSettings;
            tray.InfoRequested += OpenInfo;
            tray.PickColorRequested += () => PickScreenColor(preDelayMs: 250);

            hotkeys = new HotkeyService();
            hotkeys.Pressed += action => Dispatcher.BeginInvoke(() => OnHotkey(action)); // leave the window procedure first
            hotkeys.Reregister(AppServices.Settings);
        }
        catch (Exception ex)
        {
            // Without a tray icon there is no way to reach or close this process, so it must not linger.
            AppLog.Error("Start fehlgeschlagen", ex);
            hotkeys?.Dispose();
            hotkeys = null;
            tray?.Dispose();
            tray = null;
            notifier?.Dispose();
            notifier = null;
            SingleInstance.Release();
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SessionDefaults.Flush(); // last tool settings changed within the write delay
        hotkeys?.Dispose();
        tray?.Dispose();
        notifier?.Dispose();
        SingleInstance.Release();
        base.OnExit(e);
    }

#if DEBUG
    /// <summary>Developer check: lay the workspace window out against synthetic data, render it to a PNG, exit. Never shows a window.</summary>
    private async void DebugRenderWorkspace(string outputPath)
    {
        try
        {
            await WorkspaceDebugRender.RunAsync(outputPath);
            Shutdown(0);
        }
        catch (Exception ex)
        {
            AppLog.Error("--debug-render-workspace fehlgeschlagen", ex);
            Shutdown(1);
        }
    }

    /// <summary>Developer check (`--debug-render-info out.png`): renders the info window hidden.</summary>
    private async void DebugRenderInfo(string outputPath)
    {
        try
        {
            await InfoDebugRender.RunAsync(outputPath);
            Shutdown(0);
        }
        catch (Exception ex)
        {
            AppLog.Error("--debug-render-info fehlgeschlagen", ex);
            Shutdown(1);
        }
    }

    /// <summary>Developer check (`--debug-render-settings out.png`): renders the four sections hidden, with fake services, to out-aufnahme.png etc.</summary>
    private async void DebugRenderSettings(string outputPath)
    {
        try
        {
            await SettingsDebugRender.RunAsync(outputPath);
            Shutdown(0);
        }
        catch (Exception ex)
        {
            AppLog.Error("--debug-render-settings fehlgeschlagen", ex);
            Shutdown(1);
        }
    }

    /// <summary>Developer check: register the hotkeys, log the resulting table and exit at once. Not part of release builds.</summary>
    private void DebugHotkeys()
    {
        try
        {
            AppServices.Initialize();
            using var service = new HotkeyService();
            service.Reregister(AppServices.Settings);
            foreach (var action in Enum.GetValues<HotkeyAction>())
                AppLog.Write($"[debug-hotkeys] {action}: effective={service.Effective[action].ToStorageString()} fallback={service.UsedFallback[action]}");
            Shutdown(0);
        }
        catch (Exception ex)
        {
            AppLog.Error("--debug-hotkeys fehlgeschlagen", ex);
            Shutdown(1);
        }
    }
#endif

    /// <summary>The tray menu item has just closed; give the menu a moment to disappear so it is not part of the picture.</summary>
    private async void RunFromTray(bool openEditor)
    {
        try
        {
            await captureFlow!.RunAsync(CaptureSource.Region, openEditor, preDelayMs: 250);
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme aus dem Infobereich fehlgeschlagen", ex);
        }
    }

    private void OnHotkey(HotkeyAction action)
    {
        var flow = captureFlow;
        if (flow is null) return;
        switch (action)
        {
            case HotkeyAction.CaptureQuick: _ = flow.RunAsync(CaptureSource.Region, openEditor: false); break;
            case HotkeyAction.CaptureEdit: _ = flow.RunAsync(CaptureSource.Region, openEditor: true); break;
            case HotkeyAction.CaptureActiveWindow: _ = flow.RunAsync(CaptureSource.ActiveWindow, openEditor: false); break;
            case HotkeyAction.CaptureFullScreen: _ = flow.RunAsync(CaptureSource.FullScreen, openEditor: false); break;
            case HotkeyAction.CaptureLastRegion: _ = flow.RunAsync(CaptureSource.LastRegion, openEditor: false); break;
            case HotkeyAction.CaptureDelayed:
                _ = flow.RunAsync(CaptureSource.Region, openEditor: false, AppServices.Settings.CaptureDelaySeconds);
                break;
            case HotkeyAction.OpenWorkspace: OpenWorkspace(); break;
            case HotkeyAction.ColorPicker: PickScreenColor(preDelayMs: 0); break;
        }
    }

    /// <summary>Full-screen colour picker: the colour goes to the clipboard as "#RRGGBB" and a note next to the tray says so.</summary>
    private void PickScreenColor(int preDelayMs)
    {
        if (notifier is { } toast) _ = ColorPickerOverlay.PickAndCopyAsync(toast.Show, preDelayMs, toast.HideNow);
    }

    /// <summary>
    /// One workspace window at a time: bring the open one to the front, otherwise create it. <paramref name="atTray"/> (a click
    /// on the tray icon or its menu) puts it into the corner next to the icon, in its remembered size; otherwise it opens
    /// where it was last closed.
    /// </summary>
    private void OpenWorkspace() => OpenWorkspace(atTray: false);

    private DateTime? workspaceOpenedByClick;

    /// <summary>Left click on the tray icon: open the collection at the icon, or close it when it was just in front.</summary>
    private void ToggleWorkspaceFromIcon()
    {
        var now = DateTime.UtcNow;
        var open = workspaceWindow;
        var action = Spruce.Core.Geometry.TrayToggle.Decide(
            isOpen: open is { IsVisible: true },
            isMinimized: open?.WindowState == WindowState.Minimized,
            isActive: open?.IsActive == true,
            lastDeactivated: open?.LastDeactivatedUtc,
            now,
            workspaceOpenedByClick,
            TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime));
        switch (action)
        {
            case Spruce.Core.Geometry.TrayToggle.Action.Close:
                workspaceOpenedByClick = null;
                open?.Close(); // like the window's own close button: remembers its size
                break;
            case Spruce.Core.Geometry.TrayToggle.Action.Open:
                OpenWorkspace(atTray: true);
                workspaceOpenedByClick = now;
                break;
        }
    }

    private void OpenWorkspace(bool atTray)
    {
        WorkspaceWindow? window = null;
        try
        {
            if (workspaceWindow is { } open)
            {
                open.Bring();
                if (atTray && open.WindowState == WindowState.Normal) TrayAnchor.Place(open, TrayMarginDip, topmost: false);
                return;
            }
            var settings = AppServices.Settings;
            var viewModel = new WorkspaceViewModel(
                AppServices.Layout, settings, () => AppServices.SettingsStore.Save(settings),
                settings.ActiveWorkspace, AppServices.ReloadWorkspace, new RecycleBinFileRemover());
            window = new WorkspaceWindow(viewModel, (source, openEditor) => captureFlow!.RunAsync(source, openEditor));
            window.Closed += (_, _) => workspaceWindow = null;
            workspaceWindow = window;
            if (atTray && window.WindowState == WindowState.Normal)
            {
                var placed = window;
                placed.SourceInitialized += (_, _) => TrayAnchor.Place(placed, TrayMarginDip, topmost: false); // before it becomes visible: no jump
            }
            window.Show();
            window.Activate();
        }
        catch (Exception ex)
        {
            AppLog.Error("Arbeitsbereich konnte nicht geöffnet werden", ex);
            window?.Detach(); // no leftover subscriptions on static events
            workspaceWindow = null;
        }
    }

    /// <summary>One settings window at a time: bring the open one to the front, otherwise create it.</summary>
    private void OpenSettings()
    {
        SettingsWindow? window = null;
        try
        {
            if (settingsWindow is { } open)
            {
                open.Bring();
                return;
            }
            if (hotkeys is null) return;
            var environment = new SettingsEnvironment(
                AppServices.Layout, AppServices.Settings, () => AppServices.SettingsStore.Save(AppServices.Settings),
                hotkeys, new AutostartService(new RegistryRunKey()), Environment.ProcessPath, new RegistryPrintScreenKey(),
                name =>
                {
                    AppServices.ReloadWorkspace(name);
                    SettingsEvents.RaiseActiveWorkspaceChanged(name);
                },
                path => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }),
                AppInfo.Version);
            window = new SettingsWindow(new SettingsViewModel(environment));
            window.Closed += (_, _) => settingsWindow = null;
            settingsWindow = window;
            window.Show();
            window.Activate();
        }
        catch (Exception ex)
        {
            AppLog.Error("Einstellungen konnten nicht geöffnet werden", ex);
            settingsWindow = null;
            window?.Close();
        }
    }

    /// <summary>Tray menu "Info": one window at most, a second click brings it to the front.</summary>
    private void OpenInfo()
    {
        InfoWindow? window = null;
        try
        {
            if (infoWindow is { } open)
            {
                open.Bring();
                return;
            }
            window = new InfoWindow();
            window.Closed += (_, _) => infoWindow = null;
            infoWindow = window;
            window.Show();
            window.Activate();
        }
        catch (Exception ex)
        {
            AppLog.Error("Das Info-Fenster konnte nicht geöffnet werden", ex);
            infoWindow = null;
            window?.Close();
        }
    }

    /// <summary>Exit is refused (and the editor with unsaved changes shown) while an editor still holds unsaved work.</summary>
    private void ExitApp() => Dispatcher.BeginInvoke(() =>
    {
        settingsWindow?.Close(); // gives recording hotkeys back and saves its placement
        if (EditorWindow.TryCloseAll()) Shutdown();
    });

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Unbehandelter Fehler im Oberflächenthread", e.Exception);
        e.Handled = true;
    }
}
