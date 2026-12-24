using System;
using System.IO;
using Spruce.Core.Storage;

namespace Spruce.App;

/// <summary>Appends timestamped lines to SpruceData/spruce.log; at about 1 MB it becomes spruce.log.1 (one previous file kept). Never throws.</summary>
public static class AppLog
{
    public const long MaxBytes = 1024 * 1024;

    private static readonly object Gate = new();
    private static string path = Path.Combine(new PathLayout(AppContext.BaseDirectory).DataRoot, "spruce.log");

    public static void Configure(PathLayout layout) =>
        path = Path.Combine(layout.DataRoot, "spruce.log");

    public static void Error(string context, Exception? ex) =>
        Write(ex is null ? context : $"{context}: {ex}");

    public static void Write(string message) => WriteTo(path, message, MaxBytes);

    internal static void WriteTo(string path, string message, long limit)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                try { RollIfLarge(path, limit); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // spruce.log.1 locked by a viewer: keep appending to the big file rather than lose this and every later line
                }
                File.AppendAllText(path, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {message}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // nowhere left to report to
        }
    }

    /// <summary>When <paramref name="logPath"/> has reached <paramref name="limit"/> bytes it replaces "&lt;log&gt;.1" (the older one is dropped).</summary>
    internal static void RollIfLarge(string logPath, long limit)
    {
        var file = new FileInfo(logPath);
        if (!file.Exists || file.Length < limit) return;
        File.Move(logPath, logPath + ".1", overwrite: true);
    }
}
