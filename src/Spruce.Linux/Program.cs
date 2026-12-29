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

        var folder = AppLocation.ProgramDirectory(Environment.GetEnvironmentVariable("APPIMAGE"), AppContext.BaseDirectory);
        if (!AppLocation.IsWritable(folder))
        {
            Console.Error.WriteLine($"Spruce kann in diesem Ordner nicht schreiben: {folder}");
            return 1;
        }

        return BuildApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    private static AppBuilder BuildApp()
    {
        var builder = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
        // Native Wayland scales sharply; SPRUCE_X11=1 forces the way through XWayland.
        if (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 }
            && Environment.GetEnvironmentVariable("SPRUCE_X11") != "1")
            builder = builder.UseWayland();
        return builder;
    }
}
