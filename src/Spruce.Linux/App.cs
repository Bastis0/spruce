using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Spruce.Linux.Capture;

namespace Spruce.Linux;

internal sealed class App(string[] args) : Application
{
    private Resident? resident;

    /// <summary>Raised by a second start; may come before the app is ready.</summary>
    public PendingRequest CaptureRequests { get; } = new();

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    if (args is ["--helper"]) await new HelperServer().RunAsync();
#if DEBUG
                    else if (args is ["--debug-render-overlay", var output]) OverlayDebugRender.Run(output);
                    else if (args is ["--debug-render-editor", var editorOutput, .. var rest])
                        Editor.EditorDebugRender.Run(editorOutput, rest is [var scale] ? double.Parse(scale, System.Globalization.CultureInfo.InvariantCulture) : 1);
                    else if (args is ["--debug-capture", var source])
                    {
                        using var once = new Resident(this);
                        await once.Flow.RunAsync(Enum.Parse<CaptureSource>(source));
                    }
#endif
                    else
                    {
                        resident = new Resident(this);
                        desktop.Exit += (_, _) => resident.Dispose();
                        await resident.StartAsync(desktop, CaptureRequests, captureNow: args.Contains("--capture"));
                        return; // stays until "Beenden"
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error("Start", ex);
                    Environment.ExitCode = 1;
                }
                desktop.Shutdown();
            });
        base.OnFrameworkInitializationCompleted();
    }
}
