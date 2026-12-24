using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SkiaSharp;
using Spruce.App.Clipboard;
using Spruce.App.Editor;
using Spruce.App.Tray;
using Spruce.App.Workspace;
using Spruce.Core.Geometry;
using Spruce.Core.Imaging;

namespace Spruce.App.Capture;

public enum CaptureSource { Region, ActiveWindow, FullScreen, LastRegion }

/// <summary>
/// The two capture flows: capture, save to the workspace, put on the clipboard, then either a small note next to the tray
/// (<see cref="ToastNotifier"/>) or the editor. Must be used on the UI thread. Failures are logged and shown as such a note,
/// never as a dialog.
/// </summary>
public sealed class CaptureFlow(TrayIcon tray, ToastNotifier notifier)
{
    private bool running;

    /// <summary>
    /// Runs one capture. A trigger while another capture is in progress is ignored. Never throws.
    /// <paramref name="preDelayMs"/> is a short settle time (e.g. for a closing tray menu) during which the flow already counts as busy.
    /// Returns true when a picture came out of it (saved or at least copied); false when it was ignored, cancelled or failed.
    /// </summary>
    public async Task<bool> RunAsync(CaptureSource source, bool openEditor, int delaySeconds = 0, int preDelayMs = 0)
    {
        if (running || !ScreenOverlayGate.TryEnter()) return false; // also while the colour picker is open
        running = true;
        try
        {
            try
            {
                if (preDelayMs > 0) await Task.Delay(preDelayMs);
                await WaitAsync(delaySeconds);
                return Capture(source, openEditor);
            }
            catch (Exception ex)
            {
                AppLog.Error("Aufnahme fehlgeschlagen", ex);
                SafeNotify("Aufnahme fehlgeschlagen – Details in spruce.log", isError: true);
                return false;
            }
        }
        finally
        {
            running = false; // first, so nothing below can leave the flow blocked
            ScreenOverlayGate.Exit();
            try { tray.SetTooltip(null); }
            catch (Exception ex) { AppLog.Error("Tooltip konnte nicht zurückgesetzt werden", ex); }
        }
    }

    private void SafeNotify(string text, bool isError)
    {
        try { notifier.Show(text, isError); }
        catch (Exception ex) { AppLog.Error("Hinweis konnte nicht angezeigt werden", ex); }
    }

    private async Task WaitAsync(int delaySeconds)
    {
        for (var remaining = delaySeconds; remaining > 0; remaining--)
        {
            tray.SetTooltip($"Spruce – Aufnahme in {remaining} s");
            await Task.Delay(1000);
        }
        tray.SetTooltip(null);
    }

    /// <summary>True when the capture was saved or copied; false when the user cancelled or neither worked.</summary>
    private bool Capture(CaptureSource source, bool openEditor)
    {
        var settings = AppServices.Settings;
        var workspace = AppServices.Workspace;
        var workspaceName = settings.ActiveWorkspace;

        // Our own note (up to 4 s) must not end up in the picture: gone before anything else happens.
        notifier.HideNow();

        // Everything that depends on the current foreground/cursor is read before any window of ours exists.
        var activeWindow = source == CaptureSource.ActiveWindow ? WindowDetector.ActiveWindowRect() : null;
        var cursor = Native.GetCursorPos(out var p) ? new PixelPoint(p.X, p.Y) : (PixelPoint?)null;

        using var shot = GrabScreen(notifier.HideNow, () => ScreenCapturer.CaptureVirtualScreen(settings.CaptureMouseCursor));
        var bounds = new PixelRect(
            Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN), Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN),
            shot.Width, shot.Height);

        var screenRect = ChooseRect(source, activeWindow, cursor, bounds, settings.LastRegion, ScreenCapturer.Monitors().Select(m => m.Bounds).ToList());
        if (screenRect is null)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var windows = WindowDetector.Snapshot(); // only needed (and still in sync with the shot) when the overlay opens
            if (watch.ElapsedMilliseconds > 50) AppLog.Write($"Fensterschnappschuss langsam: {windows.Nodes.Count} Rechtecke in {watch.ElapsedMilliseconds} ms");
            var picked = CaptureOverlayWindow.Show(shot, bounds, windows);
            if (picked is null) return false; // cancelled
            screenRect = new PixelRect(picked.BitmapRect.X + bounds.X, picked.BitmapRect.Y + bounds.Y, picked.BitmapRect.W, picked.BitmapRect.H);
        }

        string? id = null;
        string? imagePath = null;
        byte[]? png = null;
        bool copied;
        using (var cropped = ScreenCapturer.Crop(shot, VirtualScreen.ToBitmapRect(screenRect.Value, bounds)))
        {
            try
            {
                // A failed save (disk full, locked or read-only folder) must not lose the capture: it still goes to the clipboard.
                png = PngExporter.Encode(cropped); // once, for the file and the clipboard
                id = workspace.Add(png, DateTimeOffset.Now);
                imagePath = AppServices.Layout.ImagePath(workspaceName, id);
            }
            catch (Exception ex)
            {
                AppLog.Error("Aufnahme konnte nicht gespeichert werden", ex);
            }
            if (id is not null) RaiseWorkspaceChanged();
            copied = ClipboardService.SetCapture(cropped, imagePath, png); // without a file, no file reference (CF_HDROP)
        }

        if (source is CaptureSource.Region or CaptureSource.LastRegion) RememberRegion(screenRect.Value);

        if (id is not null && !copied) AppLog.Write($"Aufnahme {id} gespeichert, aber nicht in die Zwischenablage gelegt.");

        var (showEditor, message) = Conclude(saved: id is not null, copied, openEditor && EditorLauncher.Open is not null);
        if (showEditor) EditorLauncher.Open!(workspaceName, id!, EditorNote(copied)); // the editor does not need the clipboard
        if (message is not null) SafeNotify(message, isError: id is null || !copied);
        return id is not null || copied;
    }

    /// <summary>Hides our own note, then grabs the screen: the order is the point, so it is a seam for a test.</summary>
    internal static T GrabScreen<T>(Action hideNote, Func<T> grab)
    {
        hideNote();
        return grab();
    }

    /// <summary>The editor's status line after hotkey 2: the capture is saved, but the clipboard write failed (hotkey 1 says so in its note).</summary>
    internal static string? EditorNote(bool copied) => copied ? null : "Zwischenablage nicht verfügbar – Bild ist gespeichert";

    /// <summary>
    /// What follows a capture: open the editor (only for a saved capture), or a short message. Kept separate so the
    /// rules are testable without a screen.
    /// </summary>
    internal static (bool OpenEditor, string? Message) Conclude(bool saved, bool copied, bool openEditor)
    {
        if (!saved) return (false, copied ? "Nicht gespeichert, aber kopiert – Details in spruce.log" : "Aufnahme fehlgeschlagen – Details in spruce.log");
        if (openEditor) return (true, null);
        return (false, copied ? "Aufnahme kopiert" : "Aufnahme gespeichert – Zwischenablage nicht verfügbar");
    }

    /// <summary>Telling the workspace window is a courtesy; a failure there must not cost the clipboard.</summary>
    private static void RaiseWorkspaceChanged()
    {
        try { WorkspaceEvents.RaiseChanged(); }
        catch (Exception ex) { AppLog.Error("Arbeitsbereich konnte nicht benachrichtigt werden", ex); }
    }

    /// <summary>The rectangle in screen coordinates for sources that need no selection; null means "ask the user with the overlay".</summary>
    private static PixelRect? ChooseRect(CaptureSource source, PixelRect? activeWindow, PixelPoint? cursor, PixelRect bounds, PixelRect? lastRegion, IReadOnlyList<PixelRect> monitorBounds)
    {
        switch (source)
        {
            case CaptureSource.ActiveWindow:
                if (activeWindow is { } w && Intersects(w, bounds)) return Clamp(w, bounds);
                AppLog.Write("Kein aktives Fenster erkannt, Bereichsauswahl stattdessen.");
                return null;

            case CaptureSource.FullScreen:
                var monitors = ScreenCapturer.Monitors();
                var under = cursor is { } c ? monitors.Where(m => Contains(m.Bounds, c)).Select(m => (PixelRect?)m.Bounds).FirstOrDefault() : null;
                return under ?? monitors.Where(m => m.IsPrimary).Select(m => (PixelRect?)m.Bounds).FirstOrDefault() ?? bounds;

            case CaptureSource.LastRegion:
                if (lastRegion is { } r && r.W > 0 && r.H > 0 && VirtualScreen.IntersectsAnyMonitor(r, monitorBounds)) return Clamp(r, bounds);
                AppLog.Write("Letzter Bereich fehlt oder liegt außerhalb des Bildschirms, Bereichsauswahl stattdessen.");
                return null;

            default:
                return null;
        }
    }

    private void RememberRegion(PixelRect screenRect)
    {
        try
        {
            AppServices.Settings.LastRegion = screenRect;
            AppServices.SettingsStore.Save(AppServices.Settings);
        }
        catch (Exception ex)
        {
            AppLog.Error("Letzter Bereich konnte nicht gespeichert werden", ex);
        }
    }

    private static bool Contains(PixelRect r, PixelPoint p) => p.X >= r.X && p.X < r.X + r.W && p.Y >= r.Y && p.Y < r.Y + r.H;

    private static PixelRect Clamp(PixelRect r, PixelRect outer)
    {
        int x0 = Math.Max(r.X, outer.X), y0 = Math.Max(r.Y, outer.Y);
        int x1 = Math.Min(r.X + r.W, outer.X + outer.W), y1 = Math.Min(r.Y + r.H, outer.Y + outer.H);
        return new PixelRect(x0, y0, x1 - x0, y1 - y0);
    }

    private static bool Intersects(PixelRect a, PixelRect b) =>
        a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;
}
