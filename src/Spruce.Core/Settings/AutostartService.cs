namespace Spruce.Core.Settings;

/// <summary>The HKCU Run key (real implementation lives in Spruce.App).</summary>
public interface IRunKey
{
    string? Read(string name);
    void Write(string name, string value);
    void Delete(string name);
}

/// <summary>Keeps the Windows autostart entry in sync with the (portable, movable) exe location.</summary>
public sealed class AutostartService(IRunKey key)
{
    private const string ValueName = "Spruce";

    public bool IsEnabled(string exePath) => Matches(key.Read(ValueName), exePath);

    public void Enable(string exePath) => key.Write(ValueName, Quote(exePath));

    public void Disable() => key.Delete(ValueName);

    /// <summary>If an entry exists but points elsewhere (tool was moved), rewrites it. Returns true when it did.</summary>
    public bool RepairIfStale(string exePath)
    {
        var current = key.Read(ValueName);
        if (current is null || Matches(current, exePath)) return false;
        Enable(exePath);
        return true;
    }

    private static bool Matches(string? stored, string exePath) =>
        stored is not null && Normalize(stored).Equals(Normalize(exePath), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path) => path.Trim().Trim('"').Trim();

    private static string Quote(string exePath)
    {
        var path = Normalize(exePath);
        if (path.Length == 0) throw new ArgumentException("Der Pfad der Programmdatei fehlt.", nameof(exePath));
        return $"\"{path}\"";
    }
}
