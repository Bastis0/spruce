using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>Who holds a key. <paramref name="Own"/>: one of Spruce's actions.</summary>
public sealed record ShortcutOwner(bool Own, string Id, string Program, string Action);

/// <summary>Where the keys of Spruce's global shortcuts can be read and changed without the desktop's window.</summary>
public interface IShortcutStore
{
    /// <summary>Action id to key (0: none); empty when the desktop has no such store or knows nothing of Spruce.</summary>
    Task<IReadOnlyDictionary<string, int>> KeysAsync();

    Task<ShortcutOwner?> OwnerAsync(int key);

    Task SetAsync(string id, int key);
}

/// <summary>Sets one key, never taking it away from anybody.</summary>
public static class ShortcutAssignment
{
    /// <summary>Null when done, else what to tell the user. <paramref name="key"/> 0 removes the key.</summary>
    public static async Task<string?> AssignAsync(IShortcutStore store, string id, int key)
    {
        if (key != 0 && await store.OwnerAsync(key) is { } owner && !(owner.Own && owner.Id == id))
            return owner.Own
                ? $"{QtKeys.Display(key)} gehört schon zu „{owner.Action}“."
                : $"{QtKeys.Display(key)} gehört schon „{owner.Program}“ ({owner.Action}).";
        await store.SetAsync(id, key);
        if ((await store.KeysAsync()).TryGetValue(id, out var now) && now == key) return null;
        return key == 0 ? "Das System hat die Taste nicht entfernt." : $"Das System hat {QtKeys.Display(key)} nicht übernommen.";
    }
}

/// <summary>KDE's shortcut service (KGlobalAccel), the one its own settings window writes to.</summary>
public sealed class KdeShortcuts(string component = Portal.AppId) : IShortcutStore
{
    private const string Name = "org.kde.kglobalaccel", Root = "/kglobalaccel", Interface = "org.kde.KGlobalAccel";

    private delegate void Body(ref MessageWriter writer);

    // action id -> the four names KDE wants back: component, action, and both as shown
    private Dictionary<string, string[]> actions = [];

    public async Task<IReadOnlyDictionary<string, int>> KeysAsync()
    {
        try
        {
            using var bus = await ConnectAsync();
            actions = (await CallAsync(bus, "allActionsForComponent", "as", (ref MessageWriter w) => w.WriteArray(new[] { component, "", "", "" }),
                static (Message reply, object? _) =>
                {
                    var reader = reply.GetBodyReader();
                    var found = new List<string[]>();
                    var list = reader.ReadArrayStart(DBusType.Array);
                    while (reader.HasNext(list)) found.Add(reader.ReadArrayOfString());
                    return found;
                })).Where(a => a.Length == 4).ToDictionary(a => a[1]);
            var keys = new Dictionary<string, int>();
            foreach (var (id, names) in actions)
                keys[id] = await CallAsync(bus, "shortcutKeys", "as", (ref MessageWriter w) => w.WriteArray(names),
                    static (Message reply, object? _) =>
                    {
                        // a list of key sequences, each four keys; Spruce uses the first key of the first
                        var reader = reply.GetBodyReader();
                        var first = 0;
                        var sequences = reader.ReadArrayStart(DBusType.Struct);
                        while (reader.HasNext(sequences))
                        {
                            reader.AlignStruct();
                            var codes = reader.ReadArrayOfInt32();
                            if (first == 0 && codes.Length > 0) first = codes[0];
                        }
                        return first;
                    });
            return keys;
        }
        catch (Exception ex) // whatever goes wrong here must not undo the binding of the keys
        {
            AppLog.Write("KDE-Tasten nicht lesbar: " + ex.Message);
            return new Dictionary<string, int>();
        }
    }

    public async Task<ShortcutOwner?> OwnerAsync(int key)
    {
        using var bus = await ConnectAsync();
        var owner = await CallAsync(bus, "action", "i", (ref MessageWriter w) => w.WriteInt32(key),
            static (Message reply, object? _) => reply.GetBodyReader().ReadArrayOfString());
        return owner.Length == 4 && owner[0].Length > 0 ? new ShortcutOwner(owner[0] == component, owner[1], owner[2], owner[3]) : null;
    }

    public async Task SetAsync(string id, int key)
    {
        if (!actions.TryGetValue(id, out var names)) return; // the read back reports it
        using var bus = await ConnectAsync();
        var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, Root, Interface, "setForeignShortcutKeys", "asa(ai)");
        writer.WriteArray(names);
        var sequences = writer.WriteArrayStart(DBusType.Struct);
        if (key != 0)
        {
            writer.WriteStructureStart();
            writer.WriteArray(new[] { key, 0, 0, 0 });
        }
        writer.WriteArrayEnd(sequences);
        var message = writer.CreateMessage();
        writer.Dispose();
        await bus.CallMethodAsync(message);
    }

    private static async Task<DBusConnection> ConnectAsync()
    {
        var bus = new DBusConnection(DBusAddress.Session!);
        await bus.ConnectAsync();
        return bus;
    }

    private static Task<T> CallAsync<T>(DBusConnection bus, string member, string signature, Body body, MessageValueReader<T> read)
    {
        var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, Root, Interface, member, signature);
        body(ref writer);
        var message = writer.CreateMessage();
        writer.Dispose();
        return bus.CallMethodAsync(message, read, null);
    }
}
