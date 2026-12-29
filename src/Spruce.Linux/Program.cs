using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Spruce.Linux.Platform;

namespace Spruce.Linux;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--version"))
        {
            Console.WriteLine(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);
            return 0;
        }

        // The helper is our own child: it writes no user data, and it must run under X11.
        var helper = args is ["--helper"];

        var folder = AppLocation.ProgramDirectory(Environment.GetEnvironmentVariable("APPIMAGE"), AppContext.BaseDirectory);
        if (!helper && !AppLocation.IsWritable(folder))
        {
            Console.Error.WriteLine($"Spruce kann in diesem Ordner nicht schreiben: {folder}");
            return 1;
        }

        AppLog.Open(Path.Combine(folder, "SpruceData", "spruce.log"));
        var app = new App(args);
        IDisposable? instance = null;
        var signals = new List<PosixSignalRegistration>();
        // the helper and the debug switches run beside a resident Spruce
        if (!helper && !args.Any(a => a.StartsWith("--debug-")))
        {
            var data = Path.Combine(folder, "SpruceData");
            var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? dir : data;
            Directory.CreateDirectory(runtimeDir);
            instance = SingleInstance.TryAcquire(runtimeDir, folder, _ => Dispatcher.UIThread.Post(app.RequestCapture));
            if (instance is null) return 0;

            // a killed Spruce must not leave pictures of the screen behind: now for itself, at the next start for the rest
            RuntimeFiles.SweepStale(runtimeDir);
            foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP })
                signals.Add(PosixSignalRegistration.Create(signal, _ => RuntimeFiles.DeleteOwn(runtimeDir)));
        }

        using (instance)
            return BuildApp(app, x11: helper).StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    private static AppBuilder BuildApp(App app, bool x11)
    {
        var builder = AppBuilder.Configure(() => app).UsePlatformDetect().LogToTrace();
        // Native Wayland scales sharply; SPRUCE_X11=1 forces the way through XWayland.
        if (!x11 && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 }
            && Environment.GetEnvironmentVariable("SPRUCE_X11") != "1")
            builder = builder.UseWayland();
        return builder;
    }
}
