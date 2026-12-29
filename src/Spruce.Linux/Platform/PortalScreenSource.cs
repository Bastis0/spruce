using SkiaSharp;

namespace Spruce.Linux.Platform;

/// <summary>A frozen picture of the whole desktop. <paramref name="Path"/> is its file for the helper; Dispose removes it.</summary>
public sealed record Shot(SKBitmap Image, string Path) : IDisposable
{
    public void Dispose()
    {
        Image.Dispose();
        PortalScreenSource.TryDelete(Path);
    }
}

public interface IScreenSource
{
    /// <summary>Null when the desktop refused or something failed (logged).</summary>
    Task<Shot?> CaptureAsync();
}

public sealed class PortalScreenSource(string runtimeDir) : IScreenSource, IDisposable
{
    private Portal? portal;

    public async Task<Shot?> CaptureAsync()
    {
        try
        {
            if (portal is null)
            {
                var fresh = new Portal();
                await fresh.ConnectAsync();
                portal = fresh;
            }
            return await portal.ScreenshotAsync() is { } uri ? Take(uri, runtimeDir) : null;
        }
        catch (Exception ex)
        {
            AppLog.Error("Bildschirmaufnahme", ex);
            Dispose(); // a broken connection must not stay for the next try
            return null;
        }
    }

    /// <summary>
    /// Moves the file the portal has just written for us out of the user's pictures and reads it. A file that is not a
    /// readable PNG is left alone: nothing but a screenshot may ever be moved or deleted here.
    /// </summary>
    public static Shot? Take(Uri uri, string runtimeDir)
    {
        if (!uri.IsFile) return null;
        var target = Path.Combine(runtimeDir, $"spruce-shot-{Environment.ProcessId}-{Guid.NewGuid():N}.png");
        SKBitmap? image = null;
        try
        {
            var bytes = File.ReadAllBytes(uri.LocalPath);
            if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) && (image = SKBitmap.Decode(bytes)) is not null)
            {
                File.Move(uri.LocalPath, target);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                return new Shot(image, target);
            }
            AppLog.Write("Aufnahme nicht lesbar: " + uri.LocalPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Aufnahmedatei übernehmen", ex);
        }
        image?.Dispose();
        TryDelete(target);
        return null;
    }

    internal static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { AppLog.Error("Löschen: " + path, ex); }
    }

    public void Dispose()
    {
        portal?.Dispose();
        portal = null;
    }
}
