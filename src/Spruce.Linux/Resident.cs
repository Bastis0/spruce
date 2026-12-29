using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Spruce.Core.Geometry;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Editor;
using Spruce.Linux.Platform;
using Spruce.Linux.Tray;
using Spruce.Linux.Workspace;

namespace Spruce.Linux;

/// <summary>Everything the running Spruce consists of: helper, capture flow, tray icon and shortcuts.</summary>
internal sealed class Resident : IDisposable
{
    private readonly Application application;
    private readonly string? appImage = Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } a ? a : null;
    private readonly SharedSettings settings;
    private readonly HelperClient helper;
    private readonly PortalScreenSource screen;
    private readonly Notifier notifier = new();
    private readonly GlobalHotkeys hotkeys;
    private readonly EditorWindows editors;
    private readonly PathLayout layout;
    private readonly IClipboardTarget clipboard;
    private SpruceTray? tray;
    private WorkspaceWindow? workspace;
    private DateTime? workspaceOpenedByClick;
    private bool configuring;

    public Resident(Application application)
    {
        this.application = application;
        layout = new PathLayout(AppLocation.ProgramDirectory(appImage, AppContext.BaseDirectory));
        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? dir : layout.DataRoot;
        Directory.CreateDirectory(runtimeDir);

        settings = new SharedSettings(new SettingsStore(layout));
        helper = new HelperClient(
            () => new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--helper"), TimeSpan.FromSeconds(5));
        screen = new PortalScreenSource(runtimeDir);
        hotkeys = new GlobalHotkeys(DesktopEntry.UserApplications, settings,
            (source, delayed, edit) => Dispatcher.UIThread.Post(() => Capture(source, delayed, withEditor: edit)));
        clipboard = new HelperClipboard(helper, runtimeDir);
        editors = new EditorWindows(layout, settings, clipboard);
        EditorLauncher.Notify = text => notifier.Show(text, isError: true);
        EditorLauncher.PickScreenColor = () => PickColor(preDelayMs: 250); // the editor menu is closing
        Flow = new CaptureFlow(layout, settings, screen, helper.SelectAsync, clipboard, notifier,
            seconds => tray?.Countdown(seconds), editors.Show);
        helper.Start(); // ahead of the first screenshot, so the overlay does not wait for it
    }

    public CaptureFlow Flow { get; }

    public async Task StartAsync(IClassicDesktopStyleApplicationLifetime desktop, PendingRequest requests, bool captureNow)
    {
        tray = new SpruceTray(application, canSetUp: appImage is not null,
            capture: (source, delayed, edit) => Capture(source, delayed, preDelayMs: 300, withEditor: edit), // the menu has to be gone
            pickColor: () => PickColor(preDelayMs: 300),
            setUp: () => Configure(SetUpAsync),
            remove: () => Configure(RemoveHotkeysAsync),
            openWorkspace: ShowWorkspace,
            iconClicked: ToggleWorkspaceFromIcon,
            quit: () => desktop.TryShutdown());
        // asked before any window closes: the first unsaved editor shows its question and nothing else happens
        desktop.ShutdownRequested += (_, e) => { if (!editors.Open.MayExit()) e.Cancel = true; };
        requests.Attach(() => Dispatcher.UIThread.Post(() => Capture(CaptureSource.Region, delayed: false)));
        if (captureNow) Capture(CaptureSource.Region, delayed: false);

        if (appImage is not null) DesktopEntry.RepairIfStale(DesktopEntry.UserApplications, appImage);
        await hotkeys.ResumeAsync();
    }

    /// <summary>Left click on the icon: open the collection, or close it when it was just in front.</summary>
    private void ToggleWorkspaceFromIcon()
    {
        var now = DateTime.UtcNow;
        var action = TrayToggle.Decide(
            isOpen: workspace is { IsVisible: true },
            isMinimized: workspace?.WindowState == WindowState.Minimized,
            isActive: workspace?.IsActive == true,
            lastDeactivated: workspace?.LastDeactivatedUtc,
            now,
            workspaceOpenedByClick,
            TimeSpan.FromMilliseconds(400));
        if (action == TrayToggle.Action.Close)
        {
            workspaceOpenedByClick = null;
            workspace?.Close(); // like its own close button: remembers the size
        }
        else if (action == TrayToggle.Action.Open)
        {
            workspaceOpenedByClick = now;
            ShowWorkspace();
        }
    }

    private void ShowWorkspace()
    {
        try
        {
            if (workspace is null)
            {
                var viewModel = new WorkspaceViewModel(layout, settings, settings.Current.ActiveWorkspace,
                    name =>
                    {
                        settings.Current.ActiveWorkspace = name;
                        settings.Save();
                    },
                    new TrashFileRemover(Path.GetDirectoryName(DesktopEntry.UserApplications)!), clipboard,
                    new WorkspaceActions((name, id) => editors.Show(name, id), editors.Open.IsOpen, FileManager.Reveal));
                var window = new WorkspaceWindow(viewModel,
                    (source, edit) => configuring ? Task.FromResult(false) : Flow.RunAsync(source, withEditor: edit));
                window.Closed += (_, _) => workspace = null;
                workspace = window;
            }
            workspace.Bring();
        }
        catch (Exception ex)
        {
            AppLog.Error("Der Arbeitsbereich konnte nicht geöffnet werden", ex);
            workspace?.Detach();
            workspace = null;
            notifier.Show("Der Arbeitsbereich konnte nicht geöffnet werden – Details in spruce.log", isError: true);
        }
    }

    private void Capture(CaptureSource source, bool delayed, int preDelayMs = 0, bool withEditor = false)
    {
        // setting up or removing the shortcuts reopens the screenshot connection: not while it is in use
        if (configuring) AppLog.Write("Aufnahme übergangen: Die globalen Tasten werden gerade geändert.");
        else _ = Flow.RunAsync(source, delayed ? settings.Current.CaptureDelaySeconds : 0, preDelayMs, withEditor);
    }

    private void PickColor(int preDelayMs)
    {
        if (configuring) AppLog.Write("Farbaufnahme übergangen: Die globalen Tasten werden gerade geändert.");
        else _ = Flow.PickColorAsync(helper.PickColorAsync, helper.SetTextAsync, preDelayMs);
    }

    private async Task SetUpAsync()
    {
        screen.Dispose(); // that connection was opened without the application id
        var trigger = await hotkeys.SetUpAsync(appImage!, async () => (await screen.CaptureAsync())?.Dispose());
        screen.Dispose();
        var (text, isError) = GlobalHotkeys.SetUpNote(trigger);
        notifier.Show(text, isError);
    }

    private async Task RemoveHotkeysAsync()
    {
        if (!hotkeys.Installed)
        {
            notifier.Show("Globale Tasten sind nicht eingerichtet", isError: false);
            return;
        }
        await hotkeys.RemoveAsync();
        screen.Dispose(); // still registered under our id: the next picture would bring the permission back
        notifier.Show("Globale Tasten entfernt", isError: false);
    }

    private async void Configure(Func<Task> change)
    {
        if (configuring)
        {
            AppLog.Write("Globale Tasten: Der vorige Vorgang läuft noch (wartet auf ein Fenster des Systems?).");
            return;
        }
        if (Flow.Busy)
        {
            notifier.Show("Erst die laufende Aufnahme abschließen", isError: false);
            return;
        }
        configuring = true;
        try { await change(); }
        catch (Exception ex)
        {
            AppLog.Error("Globale Tasten", ex);
            notifier.Show("Globale Tasten: Fehler – Details in spruce.log", isError: true);
        }
        finally
        {
            configuring = false;
            AppLog.Write("Globale Tasten: Vorgang beendet.");
        }
    }

    public void SaveEditors() => editors.Open.SaveAll();

    public void Dispose()
    {
        SessionDefaults.Flush();
        GridOptions.FlushShared();
        tray?.Dispose();
        hotkeys.Dispose();
        screen.Dispose();
        helper.Dispose();
    }
}
