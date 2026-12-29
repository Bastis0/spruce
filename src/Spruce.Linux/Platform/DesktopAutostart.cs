using System.Text;
using Spruce.Core.Settings;

namespace Spruce.Linux.Platform;

/// <summary>Autostart as freedesktop.org describes it: <c>~/.config/autostart/spruce.desktop</c>, written only on the user's tick.</summary>
/// <param name="directory">The autostart folder.</param>
public sealed class DesktopAutostart(string directory) : IRunKey
{
    private const string PathKey = "X-Spruce-Path=";

    public static string UserDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "autostart");

    private string File_ => Path.Combine(directory, "spruce.desktop");

    /// <summary>Null when there is no active entry; else the program it starts, quoted as the service stores it.</summary>
    public string? Read(string name)
    {
        if (!File.Exists(File_)) return null;
        var lines = File.ReadAllLines(File_);
        if (lines.Contains("Hidden=true")) return null; // switched off in the system settings
        var path = lines.FirstOrDefault(l => l.StartsWith(PathKey, StringComparison.Ordinal))?[PathKey.Length..];
        return $"\"{path}\"";
    }

    public void Write(string name, string value)
    {
        var path = value.Trim('"');
        Directory.CreateDirectory(directory);
        File.WriteAllText(File_, "[Desktop Entry]\nType=Application\nName=Spruce\nComment=Screenshots für Anleitungen\n"
            + $"Exec={DesktopEntry.ExecValue(path)}\n{PathKey}{path}\n", new UTF8Encoding(false));
    }

    public void Delete(string name)
    {
        if (File.Exists(File_)) File.Delete(File_);
    }
}
