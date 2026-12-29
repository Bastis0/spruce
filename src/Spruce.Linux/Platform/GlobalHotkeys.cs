using System.Diagnostics;
using Spruce.Core.Settings;
using Spruce.Linux.Capture;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>Global shortcuts through the portal. The desktop decides the keys; we only propose one.</summary>
public sealed class GlobalHotkeys(
    string applicationsDir, SharedSettings shared, Action<CaptureSource, bool, bool> activated, IShortcutStore? shortcutStore = null) : IDisposable
{
    private readonly IShortcutStore store = shortcutStore ?? new KdeShortcuts();
    private IReadOnlyDictionary<string, int> keys = new Dictionary<string, int>(); // empty outside KDE
    private volatile Action<int>? recorder;
    private readonly KeyGate gate = new();
    private const string Delayed = "delayed";

    /// <summary>An XKB key name, as the portal expects it. The same default as on Windows.</summary>
    internal const string CaptureTrigger = "Print";

    private static readonly (string Id, string Description, string? Trigger)[] Shortcuts =
    [
        ("capture", "Spruce: Bereich aufnehmen", CaptureTrigger),
        ("edit", "Spruce: Aufnahme mit Editor", "Ctrl+Print"),
        ("fullscreen", "Spruce: Ganzer Bildschirm", null),
        ("lastregion", "Spruce: Letzter Bereich", null),
        (Delayed, "Spruce: Verzögerte Aufnahme", null),
        ("colorpicker", "Spruce: Farbe aufnehmen", null),
        ("workspace", "Spruce: Arbeitsbereich öffnen", null),
    ];

    private static readonly Dictionary<HotkeyAction, string> Ids = new()
    {
        [HotkeyAction.CaptureQuick] = "capture",
        [HotkeyAction.CaptureEdit] = "edit",
        [HotkeyAction.CaptureFullScreen] = "fullscreen",
        [HotkeyAction.CaptureLastRegion] = "lastregion",
        [HotkeyAction.CaptureDelayed] = Delayed,
        [HotkeyAction.ColorPicker] = "colorpicker",
        [HotkeyAction.OpenWorkspace] = "workspace",
    };

    public Action? PickColor { get; init; }
    public Action? OpenWorkspace { get; init; }

    /// <summary>The key in force for an action, null when it is not bound.</summary>
    public string? TriggerOf(HotkeyAction action)
    {
        if (portal is null || !Ids.TryGetValue(action, out var id) || !portal.Triggers.TryGetValue(id, out var trigger)) return null;
        return keys.TryGetValue(id, out var key) ? key == 0 ? "" : QtKeys.Display(key) : trigger;
    }

    public bool CanEdit => portal is not null && keys.Count > 0;

    public void Record(Action<int>? receiver) => recorder = receiver;

    /// <summary>Null when done, else what to tell the user.</summary>
    public async Task<string?> AssignAsync(HotkeyAction action, int key)
    {
        if (!CanEdit || !Ids.TryGetValue(action, out var id)) return "Die Taste lässt sich hier nicht setzen.";
        var problem = await gate.HoldAsync(async () =>
        {
            var result = await ShortcutAssignment.AssignAsync(store, id, key);
            keys = await store.KeysAsync();
            return result;
        });
        AppLog.Write($"Globale Taste {id}: {(key == 0 ? "keine" : QtKeys.Display(key))} – {problem ?? "gesetzt"}");
        return problem;
    }

    private Portal? portal;

    /// <summary>Re-reads the keys, which the user may have changed in the system settings.</summary>
    public async Task RefreshTriggersAsync()
    {
        if (portal is not { } current) return;
        await current.RefreshTriggersAsync();
        keys = await store.KeysAsync();
    }

    public bool Installed => DesktopEntry.Exists(applicationsDir);

    /// <summary>At start: only for a user who has set the shortcuts up, and only under our own id.</summary>
    public async Task ResumeAsync()
    {
        // only what was set up by a click: a new shortcut bound on its own may bring up a dialog of the desktop
        if (Installed && await BindAsync(BoundIds(shared.Current.LinuxShortcutIds)) is null) AppLog.Write("Globale Tasten: nicht gebunden.");
    }

    /// <summary>After the user's click. <paramref name="probe"/> takes and discards a picture, so the desktop asks now.</summary>
    public async Task<(string? Trigger, bool WindowShown)> SetUpAsync(string appImage, Func<Task> probe)
    {
        var shown = false;
        var all = Shortcuts.Select(s => s.Id).ToList();
        var previous = Installed ? BoundIds(shared.Current.LinuxShortcutIds) : [];
        var trigger = await SetUpAsync(Installed, previous, () =>
        {
            DesktopEntry.Install(applicationsDir, appImage);
            RefreshDesktopDatabase();
        }, BindAsync, RemoveAsync, async () =>
        {
            shared.Current.LinuxShortcutIds = all;
            shared.Save();
            await probe();
        }, async () => shown = portal is { } current && await current.ConfigureShortcutsAsync());
        return (trigger, shown);
    }

    internal static IReadOnlyList<string> BoundIds(IReadOnlyList<string>? stored) =>
        stored is { Count: > 0 } ? stored : ["capture", "fullscreen", "lastregion", Delayed];

    /// <summary>The order of setting up. A refused attempt takes back only what it created itself.</summary>
    internal static async Task<string?> SetUpAsync(bool existed, IReadOnlyList<string> previous, Action install,
        Func<IReadOnlyList<string>, Task<string?>> bind, Func<Task> remove, Func<Task> probe, Func<Task<bool>>? configure = null)
    {
        install();
        // bind first: it waits until the desktop knows the id, and only then would the probe ask under that id
        var trigger = await bind(Shortcuts.Select(s => s.Id).ToList());
        if (trigger is null)
        {
            if (existed) await bind(previous); // the refused attempt closed the working session
            else await remove();
            return null;
        }
        await probe();
        // the desktop shows its key window only for shortcuts it has not seen: without this, a second click does nothing
        if (configure is not null && existed && Shortcuts.All(s => previous.Contains(s.Id))) await configure();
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
        shared.Current.LinuxShortcutIds = null;
        shared.Save();
        DesktopEntry.Remove(applicationsDir);
        RefreshDesktopDatabase();
    }

    private async Task<string?> BindAsync(IReadOnlyList<string> ids)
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
                    var trigger = await fresh.BindShortcutsAsync(Shortcuts.Where(s => ids.Contains(s.Id)).ToArray(), Activated);
                    keys = await store.KeysAsync();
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
        if (recorder is { } receiver && keys.TryGetValue(id, out var key) && key != 0)
        {
            receiver(key); // pressed into a waiting key field
            return;
        }
        if (gate.Closed) return;
        switch (id)
        {
            case "capture": activated(CaptureSource.Region, false, false); break;
            case "edit": activated(CaptureSource.Region, false, true); break;
            case "fullscreen": activated(CaptureSource.FullScreen, false, false); break;
            case "lastregion": activated(CaptureSource.LastRegion, false, false); break;
            case Delayed: activated(CaptureSource.Region, true, false); break;
            case "colorpicker": PickColor?.Invoke(); break;
            case "workspace": OpenWorkspace?.Invoke(); break;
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
        keys = new Dictionary<string, int>();
    }
}
