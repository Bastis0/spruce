using System;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Threading;

namespace Spruce.App.Tray;

/// <summary>The notification-area icon: Spruce's only permanent presence.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon notifyIcon;
    private readonly Icon icon;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;

    public event Action? CaptureQuickRequested;
    public event Action? CaptureEditRequested;
    public event Action? PickColorRequested;
    /// <summary>Left click on the icon: toggles the collection window.</summary>
    public event Action? IconClicked;
    public event Action? OpenWorkspaceRequested;
    public event Action? OpenSettingsRequested;
    public event Action? InfoRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        icon = CreateIcon();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Aufnahme", null, (_, _) => CaptureQuickRequested?.Invoke());
        menu.Items.Add("Aufnahme mit Editor", null, (_, _) => CaptureEditRequested?.Invoke());
        menu.Items.Add("Farbe vom Bildschirm aufnehmen", null, (_, _) => PickColorRequested?.Invoke());
        menu.Items.Add("Arbeitsbereich öffnen", null, (_, _) => OpenWorkspaceRequested?.Invoke());
        menu.Items.Add("Einstellungen …", null, (_, _) => OpenSettingsRequested?.Invoke());
        menu.Items.Add("Info", null, (_, _) => InfoRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => ExitRequested?.Invoke());

        notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "Spruce",
            ContextMenuStrip = menu,
            Visible = true,
        };
        // a left click opens the collection, the next one closes it again (right click keeps the menu)
        notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) IconClicked?.Invoke();
        };
    }

    /// <summary>Tooltip next to the icon (e.g. a countdown); null restores the default. Truncated to the 63 characters Windows allows.</summary>
    public void SetTooltip(string? text)
    {
        var value = string.IsNullOrEmpty(text) ? "Spruce" : text.Length > 63 ? text[..63] : text;
        if (dispatcher.CheckAccess()) notifyIcon.Text = value;
        else dispatcher.BeginInvoke(() => notifyIcon.Text = value);
    }

    public void Dispose()
    {
        notifyIcon.Visible = false;
        notifyIcon.ContextMenuStrip?.Dispose();
        notifyIcon.Dispose();
        icon.Dispose();
    }

    /// <summary>
    /// The camera icon from the embedded Assets/spruce.ico (16-256 px). The size is picked to match the system's small-icon
    /// metric, so Windows shows the hand-simplified 16/20/24 px images next to the clock instead of a scaled-down large one.
    /// </summary>
    private static Icon CreateIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/spruce.ico"))
            ?? throw new InvalidOperationException("Das Symbol Assets/spruce.ico fehlt in der Anwendung.");
        using var stream = resource.Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
