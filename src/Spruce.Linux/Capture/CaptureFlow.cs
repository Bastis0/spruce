using SkiaSharp;
using Spruce.Core.Geometry;
using Spruce.Core.Imaging;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Platform;
using Spruce.Linux.Workspace;

namespace Spruce.Linux.Capture;

public enum CaptureSource { Region, FullScreen, LastRegion }

public interface IClipboardTarget
{
    /// <summary>The picture, and its file when it was saved. False when the clipboard could not be written.</summary>
    Task<bool> SetCaptureAsync(byte[] png, string? filePath);
}

public interface INotifier
{
    void Show(string text, bool isError);

    /// <summary>Takes our own note off the screen, so it does not end up in the picture.</summary>
    Task HideAsync();
}

/// <summary>Capture, save to the workspace, put on the clipboard, say so. As <c>Spruce.App</c>'s flow without the editor.</summary>
public sealed class CaptureFlow(
    PathLayout layout, SharedSettings shared, IScreenSource screen,
    Func<string, Task<PixelRect?>> select, IClipboardTarget clipboard, INotifier notifier,
    Action<int?>? countdown = null, Action<string, string, string?>? openEditor = null)
{
    private const string Failed = "Aufnahme fehlgeschlagen – Details in spruce.log";
    private bool running;

    /// <summary>A capture is in progress (from the trigger until the note).</summary>
    public bool Busy => running;

    /// <summary>
    /// Runs one capture; a trigger while one is in progress is ignored. Never throws.
    /// <paramref name="preDelayMs"/> lets a closing tray menu disappear. True when the picture was saved or copied.
    /// </summary>
    public async Task<bool> RunAsync(CaptureSource source, int delaySeconds = 0, int preDelayMs = 0, bool withEditor = false)
    {
        if (running) return false;
        running = true;
        try
        {
            if (preDelayMs > 0) await Task.Delay(preDelayMs);
            for (var remaining = delaySeconds; remaining > 0; remaining--)
            {
                countdown?.Invoke(remaining);
                await Task.Delay(1000);
            }
            if (delaySeconds > 0) countdown?.Invoke(null);
            await notifier.HideAsync(); // directly before the grab: a note may have appeared during the wait
            return await CaptureAsync(source, withEditor);
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme fehlgeschlagen", ex);
            notifier.Show(Failed, isError: true);
            return false;
        }
        finally
        {
            running = false;
        }
    }

    /// <summary>
    /// "Farbe vom Bildschirm aufnehmen": freeze the screen, let the user click a pixel, copy its "#RRGGBB". Never at the
    /// same time as a capture. Never throws.
    /// </summary>
    public async Task PickColorAsync(Func<string, Task<string?>> pick, Func<string, Task<bool>> copy, int preDelayMs = 0,
        bool announce = true)
    {
        if (running) return;
        running = true;
        try
        {
            if (preDelayMs > 0) await Task.Delay(preDelayMs);
            await notifier.HideAsync(); // our own note must not be in the frozen picture
            using var shot = await screen.CaptureAsync() ?? throw new IOException("Keine Bildschirmaufnahme");
            if (await pick(shot.Path) is not { } hex) return;
            var copied = await copy(hex);
            if (announce) notifier.Show(copied ? $"{hex} kopiert" : $"{hex} – Zwischenablage nicht verfügbar", !copied);
        }
        catch (Exception ex)
        {
            AppLog.Error("Farbe vom Bildschirm aufnehmen fehlgeschlagen", ex);
            notifier.Show("Farbe konnte nicht aufgenommen werden – Details in spruce.log", isError: true);
        }
        finally
        {
            running = false;
        }
    }

    private async Task<bool> CaptureAsync(CaptureSource source, bool withEditor)
    {
        var settings = shared.Current;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var shot = await screen.CaptureAsync();
        AppLog.Write($"Bildschirmaufnahme nach {clock.ElapsedMilliseconds} ms");
        if (shot is null)
        {
            notifier.Show(Failed, isError: true);
            return false;
        }

        var whole = new PixelRect(0, 0, shot.Image.Width, shot.Image.Height);
        PixelRect? rect = source switch
        {
            CaptureSource.FullScreen => whole, // Wayland does not tell where the pointer is: the whole desktop
            CaptureSource.LastRegion when settings.LastRegion is { } last && (settings.LastRegionPicture ?? whole) == whole => PixelRectMath.Intersect(last, whole),
            _ => null,
        };
        if (rect is null)
        {
            if (await select(shot.Path) is not { } picked) return false; // cancelled
            rect = PixelRectMath.Intersect(picked, whole);
        }
        if (rect is not { } r) return false;

        using var cropped = new SKBitmap();
        if (!shot.Image.ExtractSubset(cropped, SKRectI.Create(r.X, r.Y, r.W, r.H))) throw new InvalidOperationException($"Ausschnitt {r} nicht möglich");
        var png = PngExporter.Encode(cropped);
        var file = TrySave(png, settings.ActiveWorkspace); // a failed save must not lose the capture
        var copied = await clipboard.SetCaptureAsync(png, file);

        if (source != CaptureSource.FullScreen) Remember(r, whole);
        if (withEditor && file is not null && openEditor is not null)
        {
            // the editor does not need the clipboard; a failure goes to its status line
            openEditor(settings.ActiveWorkspace, Path.GetFileNameWithoutExtension(file), copied ? null : "Zwischenablage nicht verfügbar – Bild ist gespeichert");
        }
        else
        {
            var (text, isError) = Conclude(saved: file is not null, copied);
            notifier.Show(text, isError);
        }
        return file is not null || copied;
    }

    private static (string Text, bool IsError) Conclude(bool saved, bool copied) => (saved, copied) switch
    {
        (true, true) => ("Aufnahme kopiert", false),
        (true, false) => ("Aufnahme gespeichert – Zwischenablage nicht verfügbar", true),
        (false, true) => ("Nicht gespeichert, aber kopiert – Details in spruce.log", true),
        (false, false) => (Failed, true),
    };

    private string? TrySave(byte[] png, string workspace)
    {
        try
        {
            var id = new WorkspaceStore(layout, workspace).Add(png, DateTimeOffset.Now);
            RaiseWorkspaceChanged();
            return layout.ImagePath(workspace, id);
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme konnte nicht gespeichert werden", ex);
            return null;
        }
    }

    private static void RaiseWorkspaceChanged()
    {
        try { WorkspaceEvents.RaiseChanged(); }
        catch (Exception ex) { AppLog.Error("Arbeitsbereich konnte nicht benachrichtigt werden", ex); }
    }

    private void Remember(PixelRect region, PixelRect picture)
    {
        try
        {
            shared.Current.LastRegion = region;
            shared.Current.LastRegionPicture = picture;
            shared.Save();
        }
        catch (Exception ex)
        {
            AppLog.Error("Letzter Bereich konnte nicht gespeichert werden", ex);
        }
    }
}
