using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Spruce.Linux.Capture;

namespace Spruce.Linux.Tray;

/// <summary>
/// The icon in the notification area: Spruce's only permanent presence. Lists only what already works.
/// The menu is never changed once it is exported: Avalonia then renumbers every entry, and under Plasma the next
/// attempt to open the menu does nothing. That is why both shortcut entries are always there.
/// </summary>
internal sealed class SpruceTray : IDisposable
{
    private readonly TrayIcon icon;

    public SpruceTray(Application application, bool canSetUp, Action<CaptureSource, bool> capture,
        Action setUp, Action remove, Action quit)
    {
        var setUpItem = Item("Globale Tasten einrichten", setUp);
        setUpItem.IsEnabled = canSetUp; // the desktop file has to point at an AppImage

        var menu = new NativeMenu
        {
            Item("Aufnahme", () => capture(CaptureSource.Region, false)),
            Item("Ganzer Bildschirm", () => capture(CaptureSource.FullScreen, false)),
            Item("Letzter Bereich", () => capture(CaptureSource.LastRegion, false)),
            Item("Verzögerte Aufnahme", () => capture(CaptureSource.Region, true)),
            new NativeMenuItemSeparator(),
            setUpItem,
            Item("Globale Tasten entfernen", remove),
            new NativeMenuItemSeparator(),
            Item("Beenden", quit),
        };

        using var stream = AssetLoader.Open(new Uri("avares://spruce/Assets/spruce.ico"));
        icon = new TrayIcon { ToolTipText = "Spruce", Icon = new WindowIcon(stream), Menu = menu };
        icon.Clicked += (_, _) =>
        {
            AppLog.Write("Linksklick im Infobereich: Aufnahme");
            capture(CaptureSource.Region, false); // until there is a workspace window to open
        };
        TrayIcon.SetIcons(application, [icon]);
    }

    private static NativeMenuItem Item(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) =>
        {
            AppLog.Write("Menü: " + header);
            action();
        };
        return item;
    }

    public void Countdown(int? seconds) =>
        icon.ToolTipText = seconds is { } s ? $"Spruce – Aufnahme in {s} s" : "Spruce";

    public void Dispose() => icon.Dispose();
}
