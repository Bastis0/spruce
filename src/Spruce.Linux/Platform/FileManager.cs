using System.Diagnostics;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>"Im Dateimanager zeigen": the file selected where the file manager can do that, else its folder opened.</summary>
public static class FileManager
{
    public static async void Reveal(string? file, string folder)
    {
        try
        {
            if (file is not null && await TryShowItemAsync(file)) return;
            Open(file is null ? folder : Path.GetDirectoryName(file)!);
        }
        catch (Exception ex)
        {
            AppLog.Error("Der Dateimanager konnte nicht geöffnet werden", ex);
        }
    }

    public static void Open(string folder)
    {
        var start = new ProcessStartInfo("xdg-open");
        start.ArgumentList.Add(folder);
        using var process = Process.Start(start);
    }

    internal static string FileUri(string path) => "file://" + string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private static async Task<bool> TryShowItemAsync(string file)
    {
        try
        {
            using var bus = new DBusConnection(DBusAddress.Session!);
            await bus.ConnectAsync();
            var writer = bus.GetMessageWriter();
            writer.WriteMethodCallHeader("org.freedesktop.FileManager1", "/org/freedesktop/FileManager1",
                "org.freedesktop.FileManager1", "ShowItems", "ass");
            writer.WriteArray(new[] { FileUri(file) });
            writer.WriteString("");
            var message = writer.CreateMessage();
            writer.Dispose();
            await bus.CallMethodAsync(message);
            return true;
        }
        catch (DBusExceptionBase ex)
        {
            AppLog.Write("Dateimanager ohne ShowItems: " + ex.Message);
            return false;
        }
    }
}
