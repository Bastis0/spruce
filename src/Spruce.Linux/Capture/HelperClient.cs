using System.Diagnostics;
using System.Text;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Capture;

/// <summary>
/// The app's side of the resident X11 helper (<see cref="HelperServer"/>): it shows the overlay and owns the clipboard.
/// Commands go to its standard input, answers start with "@". The helper is started on first use and again after it died.
/// </summary>
public sealed class HelperClient(Func<ProcessStartInfo> command, TimeSpan readyTimeout, TimeSpan? silence = null) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private Process? process;

    /// <summary>Starts the helper ahead of time, so the first capture does not pay for it.</summary>
    public void Start() => Running();

    /// <summary>The picked rectangle in image pixels; null when the user cancelled. Throws when the helper failed.</summary>
    public Task<PixelRect?> SelectAsync(string imagePath) => Overlay<PixelRect?>("show " + imagePath, OverlayProtocol.TryRead);

    /// <summary>The colour ("#RRGGBB") clicked in the picture; null when the user cancelled. Throws when the helper failed.</summary>
    public Task<string?> PickColorAsync(string imagePath) => Overlay<string?>("pick " + imagePath, OverlayProtocol.TryReadColor);

    private delegate bool Reader<T>(string line, out T answer);

    private Task<T> Overlay<T>(string request, Reader<T> read) => Exchange(async helper =>
    {
        var clock = Stopwatch.StartNew();
        await helper.StandardInput.WriteLineAsync(request);
        // the deadline only covers getting visible: the user may take as long as they like to choose
        if (await NextAnswer(helper, readyTimeout) != "ready") throw new IOException("Überlagerung wurde nicht sichtbar");
        AppLog.Write($"Überlagerung sichtbar nach {clock.ElapsedMilliseconds} ms");
        // choosing may take as long as the user likes, but the helper says "alive" meanwhile: silence means it hangs
        string answer;
        do answer = await NextAnswer(helper, silence ?? TimeSpan.FromSeconds(15));
        while (answer == "alive");
        if (!read(answer, out var chosen)) throw new IOException("Unverständliche Antwort: " + answer);
        return chosen;
    });

    public Task<bool> SetTextAsync(string text) => Copy("cliptext " + text);

    public Task<bool> SetClipboardAsync(string imagePath, bool withFileReference) =>
        Copy((withFileReference ? "clip " : "clipimage ") + imagePath);

    private async Task<bool> Copy(string request)
    {
        try
        {
            return await Exchange(async helper =>
            {
                await helper.StandardInput.WriteLineAsync(request);
                return await NextAnswer(helper, readyTimeout) == "clipped";
            });
        }
        catch (Exception ex)
        {
            AppLog.Error("Zwischenablage", ex);
            return false;
        }
    }

    private async Task<T> Exchange<T>(Func<Process, Task<T>> talk)
    {
        await gate.WaitAsync();
        try { return await talk(Running()); }
        catch
        {
            Stop(); // whatever state it is in, the next request gets a fresh one
            throw;
        }
        finally { gate.Release(); }
    }

    private Process Running()
    {
        if (process is { HasExited: false }) return process;
        process?.Dispose();
        var start = command();
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.StandardInputEncoding = new UTF8Encoding(false);
        start.StandardOutputEncoding = Encoding.UTF8;
        return process = Process.Start(start) ?? throw new IOException("X11-Helfer ließ sich nicht starten");
    }

    /// <summary>The next line starting with "@", without it. Anything else on the helper's output is ignored.</summary>
    private static async Task<string> NextAnswer(Process helper, TimeSpan timeout)
    {
        using var deadline = new CancellationTokenSource(timeout);
        while (await helper.StandardOutput.ReadLineAsync(deadline.Token) is { } line)
            if (line.StartsWith('@')) return line[1..];
        throw new IOException("X11-Helfer hat sich beendet");
    }

    private void Stop()
    {
        if (process is null) return;
        try { process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { /* already gone */ }
        process.Dispose();
        process = null;
    }

    public void Dispose()
    {
        // closing its input tells the helper to leave; the clipboard stays with the desktop's clipboard manager
        try { process?.StandardInput.Close(); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException) { }
        if (process is not null && !process.WaitForExit(500)) Stop();
        process?.Dispose();
        process = null;
    }
}
