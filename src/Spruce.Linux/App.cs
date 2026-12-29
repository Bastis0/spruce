using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Spruce.Linux.Capture;

namespace Spruce.Linux;

internal sealed class App(string[] args) : Application
{
    private Resident? resident;

    /// <summary>Raised by a second start; may come before the app is ready.</summary>
    public PendingRequest CaptureRequests { get; } = new();

    private IClassicDesktopStyleApplicationLifetime? Desktop => ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

    public override void Initialize()
    {
        FontSetup.Install();
        RequestedThemeVariant = ThemeVariant.Light; // Spruce's surfaces are light, also on a dark desktop
        var fluent = new FluentTheme();
        fluent.Palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = Color.Parse("#1F5C3A") };
        Styles.Add(fluent);
        Styles.Add(new StyleInclude(new Uri("avares://spruce/")) { Source = new Uri("avares://spruce/Theme/Theme.axaml") });
    }

    /// <summary>A signal asks to end: leave in order. From any thread.</summary>
    public void RequestExit() => Dispatcher.UIThread.Post(() =>
    {
        resident?.SaveEditors(); // no question now: whoever sent the signal will not wait for an answer
        Desktop?.Shutdown();
    });

    /// <summary>As the Windows app: log, and keep running where possible, rather than vanish with unsaved work.</summary>
    private static void LogUnhandled()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Write("FEHLER Unbehandelter Fehler: " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("Unbeobachteter Fehler in einer Aufgabe", e.Exception);
            e.SetObserved();
        };
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            AppLog.Error("Unbehandelter Fehler im Oberflächenthread", e.Exception);
            e.Handled = true;
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    if (args is ["--helper"]) await new HelperServer().RunAsync();
#if DEBUG
                    else if (args is ["--debug-render-overlay", var output, .. var mode]) OverlayDebugRender.Run(output, pickColor: mode is ["pick"]);
                    else if (args is ["--debug-render-workspace", var workspaceOutput, .. var options])
                        Workspace.WorkspaceDebugRender.Run(workspaceOutput,
                            options is [var factor, ..] ? double.Parse(factor, System.Globalization.CultureInfo.InvariantCulture) : 1,
                            options is [_, var state] ? state : "");
                    else if (args is ["--debug-render-info", var infoOutput])
                        Info.InfoDebugRender.Run(infoOutput);
                    else if (args is ["--debug-render-manual", var manualOutput, .. var chapter])
                        Manual.ManualDebugRender.Run(manualOutput, chapter is [var number] ? int.Parse(number) : 0);
                    else if (args is ["--debug-render-settings", var settingsOutput, .. var zoom])
                        Settings.SettingsDebugRender.Run(settingsOutput,
                            zoom is [var z] ? double.Parse(z, System.Globalization.CultureInfo.InvariantCulture) : 1);
                    else if (args is [var flag, var editorOutput, .. var rest] && flag.StartsWith("--debug-render-editor", StringComparison.Ordinal))
                        Editor.EditorDebugRender.Run(editorOutput,
                            rest is [var scale, ..] ? double.Parse(scale, System.Globalization.CultureInfo.InvariantCulture) : 1,
                            rest is [_, var width] ? int.Parse(width) : 1100,
                            flag["--debug-render-editor".Length..].TrimStart('-'));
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
                        LogUnhandled();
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
