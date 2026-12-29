using System.Reflection;
using Avalonia;
using Avalonia.Controls;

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
        return BuildApp(args, x11: helper).StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    private static AppBuilder BuildApp(string[] args, bool x11)
    {
        var builder = AppBuilder.Configure(() => new App(args)).UsePlatformDetect().LogToTrace();
        // Native Wayland scales sharply; SPRUCE_X11=1 forces the way through XWayland.
        if (!x11 && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 }
            && Environment.GetEnvironmentVariable("SPRUCE_X11") != "1")
            builder = builder.UseWayland();
        return builder;
    }
}
