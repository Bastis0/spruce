using System;
using System.Threading.Tasks;
using Spruce.App.Capture;
using Spruce.App.Clipboard;
using Spruce.Core.Geometry;

namespace Spruce.App.Editor;

/// <summary>
/// "Farbe vom Bildschirm aufnehmen": freezes the screen, lets the user click any pixel (a loupe follows the pointer) and returns
/// its colour as "#RRGGBB". Used by the global hotkey, the tray menu and the editor's menu.
/// </summary>
public static class ColorPickerOverlay
{
    private static bool running;

    /// <summary>
    /// Takes a screenshot of the whole virtual screen and shows the full-screen picker over it (modal, on the calling UI thread).
    /// Null when the user cancelled (Esc, right click, focus lost). Throws when the screen cannot be captured.
    /// </summary>
    public static string? PickFromScreen()
    {
        if (!ScreenOverlayGate.TryEnter()) return null; // a capture overlay (or another picker) is in progress
        try
        {
            return PickWithoutGate();
        }
        finally
        {
            ScreenOverlayGate.Exit();
        }
    }

    /// <summary>The picker itself; the caller holds <see cref="ScreenOverlayGate"/>.</summary>
    private static string? PickWithoutGate()
    {
        using var shot = ScreenCapturer.CaptureVirtualScreen(includeCursor: false);
        var bounds = new PixelRect(
            Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN), Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN),
            shot.Width, shot.Height);
        return ColorPickerWindow.Show(shot, bounds);
    }

    /// <summary>
    /// The whole feature: picks a colour, copies "#RRGGBB" to the clipboard as text and reports it through <paramref name="notify"/>
    /// (text, is-an-error; the note next to the tray). <paramref name="beforeGrab"/> runs right before the screen is captured (the caller hides its note there). <paramref name="preDelayMs"/> lets a closing menu disappear before the screen is captured. A second call
    /// while one is running is ignored. Never throws; failures are logged and reported.
    /// </summary>
    public static async Task PickAndCopyAsync(Action<string, bool> notify, int preDelayMs = 0, Action? beforeGrab = null)
    {
        if (running || !ScreenOverlayGate.TryEnter()) return; // a capture overlay (or another picker) is in progress
        running = true;
        try
        {
            if (preDelayMs > 0) await Task.Delay(preDelayMs);
            beforeGrab?.Invoke(); // our own note must not be in the frozen picture
            if (PickWithoutGate() is not { } hex) return;
            var copied = ClipboardService.SetText(hex);
            notify(copied ? $"{hex} kopiert" : $"{hex} – Zwischenablage nicht verfügbar", !copied);
        }
        catch (Exception ex)
        {
            AppLog.Error("Farbe vom Bildschirm aufnehmen fehlgeschlagen", ex);
            try
            {
                notify("Farbe konnte nicht aufgenommen werden – Details in spruce.log", true);
            }
            catch (Exception inner)
            {
                AppLog.Error("Hinweis konnte nicht angezeigt werden", inner);
            }
        }
        finally
        {
            running = false;
            ScreenOverlayGate.Exit();
        }
    }
}
