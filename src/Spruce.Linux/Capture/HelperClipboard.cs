namespace Spruce.Linux.Capture;

/// <summary>The clipboard belongs to the X11 helper; it takes files, so an unsaved picture goes through a temporary one.</summary>
public sealed class HelperClipboard(HelperClient helper, string runtimeDir) : IClipboardTarget
{
    public async Task<bool> SetCaptureAsync(byte[] png, string? filePath)
    {
        if (filePath is not null) return await helper.SetClipboardAsync(filePath, withFileReference: true);

        var temporary = Path.Combine(runtimeDir, $"spruce-clip-{Environment.ProcessId}-{Guid.NewGuid():N}.png");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var stream = new FileStream(temporary, options)) await stream.WriteAsync(png);
            return await helper.SetClipboardAsync(temporary, withFileReference: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Zwischenablage", ex);
            return false;
        }
        finally
        {
            Platform.PortalScreenSource.TryDelete(temporary);
        }
    }
}
