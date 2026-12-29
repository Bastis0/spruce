using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Platform;
using Spruce.Linux.Tray;

namespace Spruce.Linux;

internal sealed class App(string[] args) : Application
{
    private CaptureFlow? flow;

    /// <summary>A second start asked for a capture; ignored until the flow exists or while one is running.</summary>
    public void RequestCapture() => _ = flow?.RunAsync(CaptureSource.Region);

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            Dispatcher.UIThread.Post(async () =>
            {
                try { await RunAsync(); }
                catch (Exception ex)
                {
                    AppLog.Error("Start", ex);
                    Environment.ExitCode = 1;
                }
                desktop.Shutdown();
            });
        base.OnFrameworkInitializationCompleted();
    }

    private async Task RunAsync()
    {
        if (args is ["--helper"]) await new HelperServer().RunAsync();
#if DEBUG
        else if (args is ["--debug-render-overlay", var output]) OverlayDebugRender.Run(output);
        else if (args is ["--debug-capture", var source]) await CaptureOnceAsync(Enum.Parse<CaptureSource>(source));
#endif
        else if (args.Contains("--capture")) await CaptureOnceAsync(CaptureSource.Region);
        // Skeleton: there is no tray icon yet, so staying resident would leave an invisible process behind.
        else Console.WriteLine("Spruce für Linux: Diese Vorabfassung kann nur eine Aufnahme (--capture).");
    }

    private async Task CaptureOnceAsync(CaptureSource source)
    {
        var layout = new PathLayout(AppLocation.ProgramDirectory(Environment.GetEnvironmentVariable("APPIMAGE"), AppContext.BaseDirectory));
        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? dir : layout.DataRoot;
        Directory.CreateDirectory(runtimeDir);

        using var helper = new HelperClient(
            () => new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--helper"), TimeSpan.FromSeconds(5));
        using var screen = new PortalScreenSource(runtimeDir);
        var notifier = new Notifier();
        helper.Start(); // ahead of the screenshot, so the overlay does not wait for it
        flow = new CaptureFlow(layout, new SettingsStore(layout), screen, helper.SelectAsync,
            new HelperClipboard(helper, runtimeDir), notifier);
        await flow.RunAsync(source);
    }
}
