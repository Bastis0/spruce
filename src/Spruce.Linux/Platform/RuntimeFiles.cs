namespace Spruce.Linux.Platform;

/// <summary>
/// The short-lived pictures in the runtime folder. Their names carry the process id, so what a killed Spruce left behind
/// (a picture of the whole screen) can be told from what a running one still needs.
/// </summary>
public static class RuntimeFiles
{
    public static void SweepStale(string runtimeDir) => Delete(runtimeDir, id => !IsRunning(id));

    public static void DeleteOwn(string runtimeDir) => Delete(runtimeDir, id => id == Environment.ProcessId);

    private static void Delete(string runtimeDir, Func<int, bool> mine)
    {
        if (!Directory.Exists(runtimeDir)) return;
        foreach (var path in Directory.GetFiles(runtimeDir, "spruce-*"))
        {
            if (Path.GetExtension(path) is not (".png" or ".raw")) continue;
            var parts = Path.GetFileNameWithoutExtension(path).Split('-');
            if (parts.Length >= 3 && parts[1] is "shot" or "clip" && int.TryParse(parts[2], out var id) && mine(id))
                PortalScreenSource.TryDelete(path);
        }
    }

    private static bool IsRunning(int id)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return false; }
    }
}
