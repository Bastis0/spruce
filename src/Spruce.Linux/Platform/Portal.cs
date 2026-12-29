using System.Security.Cryptography;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>One connection to xdg-desktop-portal. The application id is announced before anything else is called on it.</summary>
public sealed class Portal : IDisposable
{
    public const string AppId = "de.mertinkat.spruce";
    private const string Bus = "org.freedesktop.portal.Desktop", Root = "/org/freedesktop/portal/desktop";

    private delegate void Body(ref MessageWriter writer);

    private readonly DBusConnection connection = new(DBusAddress.Session!);
    private string sender = "";
    private string? boundSession;

    /// <summary>Whether the desktop accepted the application id; it does so only with the desktop file installed.</summary>
    public bool Registered { get; private set; }

    public async Task ConnectAsync()
    {
        await connection.ConnectAsync();
        sender = connection.UniqueName!.TrimStart(':').Replace('.', '_');
        try
        {
            await CallAsync("org.freedesktop.host.portal.Registry", "Register", "sa{sv}", (ref MessageWriter w) =>
            {
                w.WriteString(AppId);
                w.WriteDictionary(new Dictionary<string, VariantValue>());
            });
            Registered = true;
        }
        catch (DBusExceptionBase ex)
        {
            AppLog.Write("Portal: App-Kennung nicht angenommen: " + ex.Message);
        }
    }

    /// <summary>The picture the desktop wrote, or null when it was refused.</summary>
    public async Task<Uri?> ScreenshotAsync()
    {
        var (code, results) = await RequestAsync("org.freedesktop.portal.Screenshot", "Screenshot", "sa{sv}", token => (ref MessageWriter w) =>
        {
            w.WriteString("");
            w.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
                ["interactive"] = VariantValue.Bool(false),
            });
        }, TimeSpan.FromSeconds(60));
        if (code == 0 && results.TryGetValue("uri", out var uri)) return new Uri(uri.GetString());
        AppLog.Write($"Screenshot-Portal: Antwort {code}");
        return null;
    }

    /// <summary>What the desktop reported for each bound shortcut ("" when it assigned no key).</summary>
    public IReadOnlyDictionary<string, string> Triggers { get; private set; } = new Dictionary<string, string>();

    /// <summary>
    /// Opens a shortcut session and binds; the session lives as long as this connection. Returns null when refused,
    /// otherwise the key the desktop reports for the first shortcut ("" when it assigned none).
    /// </summary>
    public async Task<string?> BindShortcutsAsync(
        IReadOnlyList<(string Id, string Description, string? Trigger)> shortcuts, Action<string> activated)
    {
        const string iface = "org.freedesktop.portal.GlobalShortcuts";
        var (code, results) = await RequestAsync(iface, "CreateSession", "a{sv}", token => (ref MessageWriter w) =>
            w.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["handle_token"] = VariantValue.String(token),
                ["session_handle_token"] = VariantValue.String(token + "session"),
            }), TimeSpan.FromSeconds(30));
        if (code != 0) return null;
        var session = results["session_handle"].GetString();

        await connection.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Sender = Bus, Interface = iface, Member = "Activated", Path = Root },
            static (Message message, object? _) =>
            {
                var reader = message.GetBodyReader();
                return (reader.ReadObjectPath().ToString(), reader.ReadString());
            },
            (Notification<(string Session, string Id)> note) =>
            {
                if (note.HasValue && note.Value.Session == session) activated(note.Value.Id);
            },
            emitOnCapturedContext: false,
            ObserverFlags.None);

        (code, var bound) = await RequestAsync(iface, "BindShortcuts", "oa(sa{sv})sa{sv}", token => (ref MessageWriter w) =>
        {
            w.WriteObjectPath(session);
            var array = w.WriteArrayStart(DBusType.Struct);
            foreach (var (id, description, trigger) in shortcuts)
            {
                var values = new Dictionary<string, VariantValue> { ["description"] = VariantValue.String(description) };
                if (trigger is not null) values["preferred_trigger"] = VariantValue.String(trigger);
                w.WriteStructureStart();
                w.WriteString(id);
                w.WriteDictionary(values);
            }
            w.WriteArrayEnd(array);
            w.WriteString("");
            w.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = VariantValue.String(token) });
        }, TimeSpan.FromMinutes(10)); // the desktop may show its own dialog
        if (code != 0) return null;
        Triggers = shortcuts.ToDictionary(s => s.Id, s => Trigger(bound, s.Id));
        boundSession = session;
        return Triggers[shortcuts[0].Id];
    }

    /// <summary>Asks the desktop for the keys of the bound shortcuts; without a session nothing changes.</summary>
    public async Task RefreshTriggersAsync()
    {
        if (boundSession is null) return;
        var (code, results) = await RequestAsync("org.freedesktop.portal.GlobalShortcuts", "ListShortcuts", "oa{sv}", token => (ref MessageWriter w) =>
        {
            w.WriteObjectPath(boundSession);
            w.WriteDictionary(new Dictionary<string, VariantValue> { ["handle_token"] = VariantValue.String(token) });
        }, TimeSpan.FromSeconds(10));
        if (code != 0 || !results.ContainsKey("shortcuts")) return;
        Triggers = Triggers.Keys.ToDictionary(id => id, id => Trigger(results, id));
    }

    /// <summary>
    /// Opens the desktop's window for changing the keys of the bound shortcuts. False without a session or on a desktop
    /// whose portal cannot do that (before version 2).
    /// </summary>
    public async Task<bool> ConfigureShortcutsAsync()
    {
        if (boundSession is null) return false;
        try
        {
            await CallAsync("org.freedesktop.portal.GlobalShortcuts", "ConfigureShortcuts", "osa{sv}", (ref MessageWriter w) =>
            {
                w.WriteObjectPath(boundSession);
                w.WriteString("");
                w.WriteDictionary(new Dictionary<string, VariantValue>());
            });
            return true;
        }
        catch (DBusExceptionBase ex)
        {
            AppLog.Write("Portal: Fenster für die Tasten nicht verfügbar: " + ex.Message);
            return false;
        }
    }

    private static string Trigger(Dictionary<string, VariantValue> results, string id)
    {
        if (!results.TryGetValue("shortcuts", out var list)) return "";
        for (var i = 0; i < list.Count; i++)
        {
            var entry = list.GetItem(i);
            if (entry.GetItem(0).GetString() != id) continue;
            return entry.GetItem(1).GetDictionary<string, VariantValue>().TryGetValue("trigger_description", out var key)
                ? key.GetString() : "";
        }
        return "";
    }

    private Task CallAsync(string iface, string member, string signature, Body body) =>
        connection.CallMethodAsync(Message(iface, member, signature, body));

    private MessageBuffer Message(string iface, string member, string signature, Body body)
    {
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Bus, Root, iface, member, signature);
        body(ref writer);
        var message = writer.CreateMessage();
        writer.Dispose();
        return message;
    }

    /// <summary>A portal request: the answer arrives as a signal on an object named after our token.</summary>
    private async Task<(uint Code, Dictionary<string, VariantValue> Results)> RequestAsync(
        string iface, string member, string signature, Func<string, Body> body, TimeSpan timeout)
    {
        // not guessable: the answer names a file that will be moved
        var token = "spruce" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var answer = new TaskCompletionSource<(uint, Dictionary<string, VariantValue>)>();
        using var match = await connection.AddMatchAsync(
            new MatchRule
            {
                Type = MessageType.Signal, Sender = Bus, Interface = "org.freedesktop.portal.Request", Member = "Response",
                Path = $"{Root}/request/{sender}/{token}",
            },
            static (Message message, object? _) =>
            {
                var reader = message.GetBodyReader();
                var code = reader.ReadUInt32();
                return (code, reader.ReadDictionaryOfStringToVariantValue());
            },
            (Notification<(uint, Dictionary<string, VariantValue>)> note) =>
            {
                if (note.HasValue) answer.TrySetResult(note.Value);
                else answer.TrySetException(note.Exception ?? new IOException("Verbindung zum Portal beendet"));
            },
            emitOnCapturedContext: false,
            // a closed or broken connection must end the wait, not leave capturing blocked until the timeout
            ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed);
        await CallAsync(iface, member, signature, body(token));
        return await answer.Task.WaitAsync(timeout);
    }

    public void Dispose() => connection.Dispose();
}
