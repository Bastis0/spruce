using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Platform;
using Spruce.Linux.Tray;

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
    private SpruceTray? tray;
    private bool configuring;

    public Resident(Application application)
    {
        this.application = application;
        var layout = new PathLayout(AppLocation.ProgramDirectory(appImage, AppContext.BaseDirectory));
        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? dir : layout.DataRoot;
        Directory.CreateDirectory(runtimeDir);

        settings = new SharedSettings(new SettingsStore(layout));
        helper = new HelperClient(
            () => new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--helper"), TimeSpan.FromSeconds(5));
        screen = new PortalScreenSource(runtimeDir);
        hotkeys = new GlobalHotkeys(DesktopEntry.UserApplications,
            (source, delayed) => Dispatcher.UIThread.Post(() => Capture(source, delayed)));
        Flow = new CaptureFlow(layout, settings, screen, helper.SelectAsync, new HelperClipboard(helper, runtimeDir), notifier,
            seconds => tray?.Countdown(seconds));
        helper.Start(); // ahead of the first screenshot, so the overlay does not wait for it
    }

    public CaptureFlow Flow { get; }

    public async Task StartAsync(IClassicDesktopStyleApplicationLifetime desktop, PendingRequest requests, bool captureNow)
    {
        tray = new SpruceTray(application, canSetUp: appImage is not null,
            capture: (source, delayed) => Capture(source, delayed, preDelayMs: 300), // the menu has to be gone
            setUp: () => Configure(SetUpAsync),
            remove: () => Configure(RemoveHotkeysAsync),
            quit: () => desktop.TryShutdown()); // an editor with unsaved changes may ask first
        requests.Attach(() => Dispatcher.UIThread.Post(() => Capture(CaptureSource.Region, delayed: false)));
        if (captureNow) Capture(CaptureSource.Region, delayed: false);

        if (appImage is not null) DesktopEntry.RepairIfStale(DesktopEntry.UserApplications, appImage);
        await hotkeys.ResumeAsync();
    }

    private void Capture(CaptureSource source, bool delayed, int preDelayMs = 0)
    {
        // setting up or removing the shortcuts reopens the screenshot connection: not while it is in use
        if (configuring) AppLog.Write("Aufnahme übergangen: Die globalen Tasten werden gerade geändert.");
        else _ = Flow.RunAsync(source, delayed ? settings.Current.CaptureDelaySeconds : 0, preDelayMs);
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

    public void Dispose()
    {
        tray?.Dispose();
        hotkeys.Dispose();
        screen.Dispose();
        helper.Dispose();
    }
}
