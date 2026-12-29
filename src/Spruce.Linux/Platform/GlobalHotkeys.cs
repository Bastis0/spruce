using System.Diagnostics;
using Spruce.Linux.Capture;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>Global shortcuts through the portal. The desktop decides the keys; we only propose one.</summary>
public sealed class GlobalHotkeys(string applicationsDir, Action<CaptureSource, bool> activated) : IDisposable
{
    private const string Delayed = "delayed";

    /// <summary>An XKB key name, as the portal expects it. The same default as on Windows.</summary>
    internal const string CaptureTrigger = "Print";

    private static readonly (string Id, string Description, string? Trigger)[] Shortcuts =
    [
        ("capture", "Spruce: Bereich aufnehmen", CaptureTrigger),
        ("fullscreen", "Spruce: Ganzer Bildschirm", null),
        ("lastregion", "Spruce: Letzter Bereich", null),
        (Delayed, "Spruce: Verzögerte Aufnahme", null),
    ];

    private Portal? portal;

    public bool Installed => DesktopEntry.Exists(applicationsDir);

    /// <summary>At start: only for a user who has set the shortcuts up, and only under our own id.</summary>
    public async Task ResumeAsync()
    {
        if (Installed && await BindAsync() is null) AppLog.Write("Globale Tasten: nicht gebunden.");
    }

    /// <summary>After the user's click. <paramref name="probe"/> takes and discards a picture, so the desktop asks now.</summary>
    public async Task<string?> SetUpAsync(string appImage, Func<Task> probe)
    {
        return await SetUpAsync(Installed, () =>
        {
            DesktopEntry.Install(applicationsDir, appImage);
            RefreshDesktopDatabase();
        }, BindAsync, RemoveAsync, probe);
    }

    /// <summary>The order of setting up. A refused attempt takes back only what it created itself.</summary>
    internal static async Task<string?> SetUpAsync(bool existed, Action install, Func<Task<string?>> bind, Func<Task> remove, Func<Task> probe)
    {
        install();
        // bind first: it waits until the desktop knows the id, and only then would the probe ask under that id
        var trigger = await bind();
        if (trigger is null)
        {
            if (existed) await bind(); // the refused attempt closed the working session
            else await remove();
            return null;
        }
        await probe();
        return trigger;
    }

    /// <summary>What to say after "einrichten", from the key the desktop reported (null: nothing was set up).</summary>
    public static (string Text, bool IsError) SetUpNote(string? trigger) => trigger switch
    {
        null => ("Globale Tasten nicht eingerichtet – Details in spruce.log", true),
        "" => ("Keine Taste vergeben – in den Systemeinstellungen unter „Kurzbefehle“ bei Spruce eintragen", true),
        _ => ("Globale Tasten eingerichtet: " + trigger, false),
    };

    /// <summary>Takes back everything: the key assignment, the screenshot permission and the desktop file.</summary>
    public async Task RemoveAsync()
    {
        Dispose();
        using var bus = new DBusConnection(DBusAddress.Session!);
        await bus.ConnectAsync();
        foreach (var (id, _, _) in Shortcuts) // KDE keeps the keys otherwise
            await TryCallAsync(bus, "org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel", "unregister", "ss",
                Portal.AppId, id);
        await TryCallAsync(bus, "org.freedesktop.impl.portal.PermissionStore", "/org/freedesktop/impl/portal/PermissionStore",
            "org.freedesktop.impl.portal.PermissionStore", "DeletePermission", "sss", "screenshot", "screenshot", Portal.AppId);
        DesktopEntry.Remove(applicationsDir);
        RefreshDesktopDatabase();
    }

    private async Task<string?> BindAsync()
    {
        Dispose();
        try
        {
            // a freshly written desktop file may not be known yet; each try needs its own connection
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var fresh = new Portal();
                await fresh.ConnectAsync();
                if (fresh.Registered)
                {
                    portal = fresh;
                    var trigger = await fresh.BindShortcutsAsync(Shortcuts, Activated);
                    AppLog.Write($"Globale Tasten gebunden, Taste für die Aufnahme: {(trigger is null ? "abgelehnt" : trigger.Length == 0 ? "keine" : trigger)}");
                    return trigger;
                }
                fresh.Dispose();
                await Task.Delay(500);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Globale Tasten", ex);
        }
        return null;
    }

    private void Activated(string id)
    {
        switch (id)
        {
            case "capture": activated(CaptureSource.Region, false); break;
            case "fullscreen": activated(CaptureSource.FullScreen, false); break;
            case "lastregion": activated(CaptureSource.LastRegion, false); break;
            case Delayed: activated(CaptureSource.Region, true); break;
        }
    }

    private static async Task TryCallAsync(DBusConnection bus, string destination, string path, string iface, string member,
        string signature, params string[] arguments)
    {
        try
        {
            var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader(destination, path, iface, member, signature);
            foreach (var argument in arguments) writer.WriteString(argument);
            var message = writer.CreateMessage();
            writer.Dispose();
            await bus.CallMethodAsync(message);
        }
        catch (DBusExceptionBase ex)
        {
            AppLog.Write($"{member} {string.Join(' ', arguments)}: {ex.Message}"); // not KDE, or nothing to remove
        }
    }

    private static void RefreshDesktopDatabase()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("kbuildsycoca6") { RedirectStandardError = true });
            process?.WaitForExit(10_000);
        }
        catch (System.ComponentModel.Win32Exception) { /* not KDE */ }
    }

    public void Dispose()
    {
        portal?.Dispose();
        portal = null;
    }
}
