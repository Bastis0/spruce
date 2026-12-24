using System;
using System.IO;
using System.Threading;

namespace Spruce.TestSupport;

/// <summary>
/// Temporary folders for tests, shared by both test projects (linked into Spruce.App.Tests). Cleaning up must never fail
/// a test: a virus scanner or the thumbnail cache may hold a file for a moment, so deleting retries briefly and then gives up.
/// </summary>
public static class TempDirectory
{
    private const int Attempts = 5;
    private const int RetryDelayMs = 40;

    /// <summary>A fresh, not yet existing path under %TEMP% (e.g. "spruce-ws-1a2b…").</summary>
    public static string NewPath(string prefix) => Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");

    /// <summary>Deletes the folder with everything in it; retries a few times and swallows IO and access errors.</summary>
    public static void Delete(string path)
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == Attempts) return; // leftovers in %TEMP% are harmless; a red test because of them is not
                Thread.Sleep(RetryDelayMs);
            }
        }
    }
}
