namespace Spruce.Linux;

/// <summary><c>SpruceData/spruce.log</c>. Until <see cref="Open"/> (tests) only standard error gets the lines. Never throws.</summary>
public static class AppLog
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();
    private static string? path;

    public static void Open(string file) => path = file;

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}";
        try { Console.Error.WriteLine(line); }
        catch (IOException) { } // the terminal Spruce was started from is gone
        if (path is null) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes) File.Move(path, path + ".old", overwrite: true);
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void Error(string what, Exception ex) => Write($"FEHLER {what}: {ex}");
}
