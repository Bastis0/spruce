using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Spruce.Linux;

internal sealed class App : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Skeleton: there is no tray icon yet, so staying resident would leave an invisible process behind.
            Console.WriteLine("Spruce für Linux: Diese Vorabfassung hat noch keine Funktionen.");
            Dispatcher.UIThread.Post(() => desktop.Shutdown());
        }
        base.OnFrameworkInitializationCompleted();
    }
}
