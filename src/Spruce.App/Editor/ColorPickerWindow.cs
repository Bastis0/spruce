using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.App.Capture;
using Spruce.App.Imaging;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;

namespace Spruce.App.Editor;

/// <summary>
/// The full-screen window of <see cref="ColorPickerOverlay"/>: the frozen screenshot, undimmed (colours must stay true), with the
/// capture overlay's 8x magnifier following the pointer and showing the "#RRGGBB" under it. Built the same careful way as
/// <see cref="CaptureOverlayWindow"/> and shares its safety logic through <see cref="FrozenScreenOverlayWindow"/>.
/// </summary>
internal sealed class ColorPickerWindow : FrozenScreenOverlayWindow
{
    private readonly SKBitmap shot;
    private readonly PixelRect virtualBounds;
    private readonly PixelRect bitmapBounds;
    private readonly Image surface = new()
    {
        Stretch = Stretch.Fill,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        IsHitTestVisible = false,
    };

    private SKImage? shotImage;
    private WriteableBitmap? frame;
    private MagnifierView? magnifier;
    private SKColor accent = new(0x1F, 0x5C, 0x3A);
    private IReadOnlyList<MonitorInfo> monitors = Array.Empty<MonitorInfo>();

    private PixelPoint cursor;
    private bool pressed;
    private bool fullRedraw = true;
    private bool dirty = true;
    private PixelRect? lastBox;

    private string? result;

    private ColorPickerWindow(SKBitmap shot, PixelRect virtualBounds) : base(virtualBounds)
    {
        this.shot = shot;
        this.virtualBounds = virtualBounds;
        bitmapBounds = new PixelRect(0, 0, shot.Width, shot.Height);

        Title = "Spruce Farbe aufnehmen";
        Cursor = Cursors.Cross;
        RenderOptions.SetBitmapScalingMode(surface, BitmapScalingMode.NearestNeighbor);
        Content = new Grid { Background = Brushes.Transparent, Children = { surface } };

        Loaded += OnLoaded;
        PreviewKeyDown += (_, e) => Guard(() => OnKey(e));
        MouseLeftButtonDown += (_, e) => Guard(() =>
        {
            pressed = true;
            e.Handled = true;
        });
        MouseLeftButtonUp += (_, e) => Guard(() =>
        {
            e.Handled = true;
            if (pressed) PickAtCursor();
        });
    }

    /// <summary>Shows the picker modally. Returns "#RRGGBB", or null when cancelled (Esc, right click, focus lost, failure).</summary>
    public static string? Show(SKBitmap virtualShot, PixelRect virtualBounds)
    {
        var window = new ColorPickerWindow(virtualShot, virtualBounds);
        window.ShowDialog();
        return window.result;
    }

    protected override FrameworkElement SurfaceElement => surface;

    protected override void Cancel() => Finish(null);

    private void Finish(string? chosen)
    {
        if (IsFinished) return;
        result = chosen;
        EndOverlay(chosen != null);
    }

    protected override void OnEnding() => CompositionTarget.Rendering -= OnRendering;

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        shotImage?.Dispose();
        magnifier?.Dispose();
        base.OnClosed(e);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TryFindResource("AccentColor") is Color c) accent = new SKColor(c.R, c.G, c.B);
            shotImage = SKImage.FromBitmap(shot);
            magnifier = new MagnifierView(accent);
            monitors = ScreenCapturer.Monitors();
            frame = BitmapInterop.CreateWriteable(shot.Width, shot.Height);
            surface.Source = frame;
            ApplySurfaceSize();

            cursor = ReadCursor();
            Render();
            CompositionTarget.Rendering += OnRendering;
        }
        catch (Exception ex)
        {
            AppLog.Error("Farbaufnahme-Überlagerung konnte nicht aufgebaut werden", ex);
            Finish(null);
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (IsFinished) return;
        try
        {
            var now = ReadCursor();
            if (now != cursor)
            {
                cursor = now;
                dirty = true;
            }
            if (dirty || fullRedraw) Render();
        }
        catch (Exception ex)
        {
            AppLog.Error("Farbaufnahme-Überlagerung: Zeichnen fehlgeschlagen", ex);
            Finish(null);
        }
    }

    // ---- input ------------------------------------------------------------------------------------------

    private PixelPoint ReadCursor() =>
        Native.GetCursorPos(out var p) ? PixelRectMath.Clamp(new PixelPoint(p.X, p.Y), virtualBounds) : cursor;

    private void OnKey(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        int step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
        switch (key)
        {
            case Key.Escape: Finish(null); break;
            case Key.Enter: PickAtCursor(); break;
            case Key.Left: Nudge(-step, 0); break;
            case Key.Right: Nudge(step, 0); break;
            case Key.Up: Nudge(0, -step); break;
            case Key.Down: Nudge(0, step); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Moves the real pointer, so the next frame follows it pixel by pixel.</summary>
    private void Nudge(int dx, int dy)
    {
        var current = ReadCursor();
        var next = PixelRectMath.Clamp(new PixelPoint(current.X + dx, current.Y + dy), virtualBounds);
        Native.SetCursorPos(next.X, next.Y);
        cursor = next;
        dirty = true;
    }

    private void PickAtCursor()
    {
        cursor = ReadCursor();
        var at = VirtualScreen.ToBitmapPoint(cursor, virtualBounds);
        if (PixelColor.HexAt(shot, at.X, at.Y) is { } hex) Finish(hex);
    }

    // ---- drawing ----------------------------------------------------------------------------------------

    private void Render()
    {
        if (frame == null || shotImage == null || magnifier == null) return;

        var at = VirtualScreen.ToBitmapPoint(cursor, virtualBounds);
        var hex = PixelColor.HexAt(shot, at.X, at.Y) ?? "";
        var label = $"{hex}   x:{cursor.X} y:{cursor.Y}";
        var (boxW, boxH) = magnifier.Measure(label);
        var area = VirtualScreen.ToBitmapRect(MonitorAt(cursor), virtualBounds);
        var box = MagnifierPlacement.Place(at, area, boxW, boxH);

        var damage = new List<PixelRect>();
        if (fullRedraw)
        {
            damage.Add(bitmapBounds);
        }
        else
        {
            if (lastBox is { } old) damage.Add(PixelRectMath.Inflate(old, 1));
            damage.Add(PixelRectMath.Inflate(box, 1));
        }

        var clips = damage.Select(d => PixelRectMath.Intersect(d, bitmapBounds)).OfType<PixelRect>().ToList();
        if (clips.Count > 0)
        {
            frame.Lock();
            try
            {
                using var skSurface = BitmapInterop.CreateSurface(frame);
                var canvas = skSurface.Canvas;
                foreach (var c in clips) // restore the untouched screenshot where the magnifier was or will be
                {
                    canvas.Save();
                    canvas.ClipRect(SKRect.Create(c.X, c.Y, c.W, c.H));
                    canvas.DrawImage(shotImage, 0, 0, new SKSamplingOptions(), null);
                    canvas.Restore();
                }
                magnifier.Draw(canvas, shotImage, at, box, label);
                foreach (var c in clips) frame.AddDirtyRect(new Int32Rect(c.X, c.Y, c.W, c.H));
            }
            finally
            {
                frame.Unlock();
            }
        }

        lastBox = box;
        fullRedraw = false;
        dirty = false;
    }

    private PixelRect MonitorAt(PixelPoint p) =>
        PixelRectMath.FirstContaining(monitors.Select(m => m.Bounds).ToList(), p) ?? virtualBounds;
}
