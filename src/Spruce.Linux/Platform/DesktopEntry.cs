using System.Text;

namespace Spruce.Linux.Platform;

/// <summary>
/// The desktop file the portal needs before it accepts our application id. Written only when the user asks for global
/// shortcuts; at start only an existing one is corrected.
/// </summary>
public static class DesktopEntry
{
    private static string File_(string applicationsDir) => Path.Combine(applicationsDir, Portal.AppId + ".desktop");

    public static string UserApplications => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");

    public static bool Exists(string applicationsDir) => File.Exists(File_(applicationsDir));

    public static void Install(string applicationsDir, string appImage)
    {
        Directory.CreateDirectory(applicationsDir);
        File.WriteAllText(File_(applicationsDir), Content(appImage), new UTF8Encoding(false));
    }

    public static bool RepairIfStale(string applicationsDir, string appImage)
    {
        try
        {
            if (!Exists(applicationsDir) || File.ReadAllText(File_(applicationsDir)) == Content(appImage)) return false;
            Install(applicationsDir, appImage);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Startdatei berichtigen", ex); // a convenience: it must not keep Spruce from starting
            return false;
        }
    }

    public static void Remove(string applicationsDir)
    {
        if (Exists(applicationsDir)) File.Delete(File_(applicationsDir));
    }

    /// <summary>A program path as the value of an Exec line.</summary>
    internal static string ExecValue(string program)
    {
        var quoted = new StringBuilder("\"");
        foreach (var c in program)
        {
            if (c is '"' or '`' or '$' or '\\') quoted.Append('\\');
            quoted.Append(c);
            if (c == '%') quoted.Append('%');
        }
        // the whole value is a string, so its backslashes are escaped once more
        return quoted.Append('"').ToString().Replace("\\", "\\\\");
    }

    private static string Content(string appImage)
    {
        var exec = ExecValue(appImage);
        return $"[Desktop Entry]\nType=Application\nName=Spruce\nComment=Screenshots für Anleitungen\nExec={exec}\nNoDisplay=true\n";
    }
}
