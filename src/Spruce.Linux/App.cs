using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Spruce.Linux.Capture;

namespace Spruce.Linux;

internal sealed class App(string[] args) : Application
{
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
#endif
        // Skeleton: there is no tray icon yet, so staying resident would leave an invisible process behind.
        else Console.WriteLine("Spruce für Linux: Diese Vorabfassung hat noch keine Funktionen.");
    }
}
