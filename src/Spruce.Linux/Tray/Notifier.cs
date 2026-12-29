using Spruce.Linux.Capture;
using Spruce.Linux.Platform;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Tray;

/// <summary>Short system notes without sound that the desktop does not keep (org.freedesktop.Notifications).</summary>
public sealed class Notifier : INotifier
{
    private const string Bus = "org.freedesktop.Notifications", Object = "/org/freedesktop/Notifications";
    private DBusConnection? connection;
    private uint id;
    private long visibleUntil;

    public void Show(string text, bool isError) => _ = ShowAsync(text, isError);

    /// <summary>Never throws.</summary>
    public async Task ShowAsync(string text, bool isError)
    {
        try
        {
            var bus = await ConnectAsync();
            var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader(Bus, Object, Bus, "Notify", "susssasa{sv}i");
            writer.WriteString("Spruce");
            writer.WriteUInt32(id);
            writer.WriteString(""); // icon: none until the package brings one
            writer.WriteString(text);
            writer.WriteString("");
            writer.WriteArray(Array.Empty<string>());
            writer.WriteDictionary(new Dictionary<string, VariantValue>
            {
                ["transient"] = VariantValue.Bool(true),
                ["suppress-sound"] = VariantValue.Bool(true),
                ["desktop-entry"] = VariantValue.String(Portal.AppId),
                ["urgency"] = VariantValue.Byte((byte)(isError ? 1 : 0)),
            });
            writer.WriteInt32(isError ? 6000 : 3000);
            var message = writer.CreateMessage();
            writer.Dispose();
            id = await bus.CallMethodAsync(message, static (Message m, object? _) => m.GetBodyReader().ReadUInt32());
            visibleUntil = Environment.TickCount64 + (isError ? 6000 : 3000);
        }
        catch (Exception ex)
        {
            AppLog.Error("Hinweis: " + text, ex);
        }
    }

    public async Task HideAsync()
    {
        if (Environment.TickCount64 >= visibleUntil) return;
        visibleUntil = 0;
        try
        {
            var bus = await ConnectAsync();
            var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader(Bus, Object, Bus, "CloseNotification", "u");
            writer.WriteUInt32(id);
            var message = writer.CreateMessage();
            writer.Dispose();
            await bus.CallMethodAsync(message);
            await Task.Delay(400); // the desktop fades it out
        }
        catch (Exception ex)
        {
            AppLog.Error("Hinweis schließen", ex);
        }
    }

    private async Task<DBusConnection> ConnectAsync()
    {
        if (connection is not null) return connection;
        var fresh = new DBusConnection(DBusAddress.Session!);
        await fresh.ConnectAsync();
        return connection = fresh;
    }
}
