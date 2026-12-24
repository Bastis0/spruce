using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.App.Imaging;
using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>
/// Full-screen, frozen, dimmed view of the already captured screenshot in which the user picks a region or a window.
/// Everything is positioned and measured in physical pixels (SetWindowPos, GetCursorPos); the picture is drawn by Skia
/// into one WriteableBitmap so that one bitmap pixel is exactly one screen pixel.
/// </summary>
public sealed partial class CaptureOverlayWindow : FrozenScreenOverlayWindow
{
    private enum PickMode { Window, Region }

    private const byte DimAlpha = 115; // ~45 % black

    private readonly SKBitmap shot;
    private readonly PixelRect virtualBounds;
    private readonly PixelRect bitmapBounds;
    private readonly WindowTree windows;
    private WindowPicker? picker;

    private SKImage? shotImage;
    private WriteableBitmap? frame;
    private MagnifierView? magnifier;
    private SKColor accent = new(0x1F, 0x5C, 0x3A);
    private IReadOnlyList<MonitorInfo> monitors = Array.Empty<MonitorInfo>();

    private PickMode mode = PickMode.Window;
    private PixelPoint cursor;
    private PixelPoint dragStart;
    private bool dragging;
    private PixelRect? hover;

    private bool dirty = true;
    private bool fullRedraw = true;
    private PixelRect? lastSelection; // bitmap space
    private PixelRect? lastMagnifier; // bitmap space

    private CaptureResult? result;

    private CaptureOverlayWindow(SKBitmap shot, PixelRect virtualBounds, WindowTree windows) : base(virtualBounds)
    {
        this.shot = shot;
        this.windows = windows;
        this.virtualBounds = virtualBounds;
        bitmapBounds = new PixelRect(0, 0, shot.Width, shot.Height);
        InitializeComponent();

        Loaded += OnLoaded;
    }

    /// <summary>
    /// Shows the overlay modally. <paramref name="windows"/> is the window snapshot with child windows (<see cref="WindowDetector.Snapshot"/>)
    /// taken together with the screenshot. In window mode the mouse wheel widens the highlight to the parent window (up to the
    /// monitor) and narrows it again. Null when cancelled (Esc, right click, focus lost) or nothing usable was picked.
    /// </summary>
    public static CaptureResult? Show(SKBitmap virtualShot, PixelRect virtualBounds, WindowTree windows)
    {
        var window = new CaptureOverlayWindow(virtualShot, virtualBounds, windows);
        window.ShowDialog();
        return window.result;
    }

    protected override FrameworkElement SurfaceElement => Surface;

    protected override void Cancel() => Finish(null);

    private void Finish(CaptureResult? chosen)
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
            picker = new WindowPicker(windows, monitors.Select(m => m.Bounds).ToList());
            frame = BitmapInterop.CreateWriteable(shot.Width, shot.Height);
            Surface.Source = frame;
            ApplySurfaceSize();

            cursor = ReadCursor();
            UpdateHover();
            Render();
            CompositionTarget.Rendering += OnRendering;
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme-Überlagerung konnte nicht aufgebaut werden", ex);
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
            if (!dirty && !fullRedraw) return;
            UpdateHover();
            Render();
        }
        catch (Exception ex)
        {
            AppLog.Error("Aufnahme-Überlagerung: Zeichnen fehlgeschlagen", ex);
            Finish(null);
        }
    }

    // ---- state ------------------------------------------------------------------------------------------------

    private PixelPoint ReadCursor()
        => Native.GetCursorPos(out var p)
            ? PixelRectMath.Clamp(new PixelPoint(p.X, p.Y), virtualBounds)
            : cursor;

    private PixelRect DragRect() => PixelRectMath.Normalize(dragStart, cursor);

    /// <summary>
    /// Window or child window under the pointer, from the snapshot taken with the screenshot (monitor rectangle when none), as
    /// widened or narrowed with the mouse wheel. Only in window mode, and not while a real drag is under way.
    /// </summary>
    private void UpdateHover()
    {
        if (mode == PickMode.Window && picker is { } p && (!dragging || PixelRectMath.IsClick(DragRect())))
        {
            p.MoveTo(cursor);
            hover = p.Current is { } r ? PixelRectMath.Intersect(r, virtualBounds) : null;
        }
        else
            hover = null;
    }

    /// <summary>Wheel up: the highlight grows to the parent window (then the monitor); wheel down: back toward the deepest window.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Guard(() =>
        {
            if (mode != PickMode.Window || picker is null || (dragging && !PixelRectMath.IsClick(DragRect()))) return;
            if (e.Delta > 0) picker.Widen();
            else if (e.Delta < 0) picker.Narrow();
            dirty = true;
            e.Handled = true;
        });
    }

    /// <summary>What a click or Enter would take right now, in screen coordinates.</summary>
    private PixelRect? ActiveRect()
    {
        if (dragging)
        {
            var r = DragRect();
            if (!PixelRectMath.IsClick(r)) return r;
        }
        return hover;
    }

    // ---- input ------------------------------------------------------------------------------------------------

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Guard(() => MouseLeftButtonDownCore(e));

    private void MouseLeftButtonDownCore(MouseButtonEventArgs e)
    {
        cursor = ReadCursor();
        dragStart = cursor;
        dragging = true;
        CaptureMouse();
        dirty = true;
        e.Handled = true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => Guard(() => MouseLeftButtonUpCore(e));

    private void MouseLeftButtonUpCore(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!dragging) return;
        cursor = ReadCursor();
        var drag = DragRect();
        dragging = false;
        ReleaseMouseCapture();

        if (!PixelRectMath.IsClick(drag))
        {
            Complete(drag);
            return;
        }

        // A click: takes the window under the pointer, but only in window mode.
        if (mode == PickMode.Window)
        {
            UpdateHover();
            if (hover is { } window)
            {
                Complete(window);
                return;
            }
        }
        dirty = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e) => Guard(() => PreviewKeyDownCore(e));

    private void PreviewKeyDownCore(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        int step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
        switch (key)
        {
            case Key.Escape:
                Finish(null);
                break;
            case Key.Space:
                if (!e.IsRepeat)
                {
                    mode = mode == PickMode.Window ? PickMode.Region : PickMode.Window;
                    dirty = true;
                }
                break;
            case Key.Enter:
                cursor = ReadCursor();
                UpdateHover();
                if (ActiveRect() is { } r)
                {
                    dragging = false;
                    ReleaseMouseCapture();
                    Complete(r);
                }
                break;
            case Key.Left: Nudge(-step, 0); break;
            case Key.Right: Nudge(step, 0); break;
            case Key.Up: Nudge(0, -step); break;
            case Key.Down: Nudge(0, step); break;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <summary>Moves the real pointer, so the next frame (and a drag in progress) follows it pixel by pixel.</summary>
    private void Nudge(int dx, int dy)
    {
        var current = ReadCursor();
        var next = PixelRectMath.Clamp(new PixelPoint(current.X + dx, current.Y + dy), virtualBounds);
        Native.SetCursorPos(next.X, next.Y);
        cursor = next;
        dirty = true;
    }

    private void Complete(PixelRect screenRect)
    {
        if (PixelRectMath.Intersect(screenRect, virtualBounds) is not { } clipped) return;
        var inBitmap = PixelRectMath.Intersect(VirtualScreen.ToBitmapRect(clipped, virtualBounds), bitmapBounds);
        if (inBitmap is not { } rect) return;
        Finish(new CaptureResult(rect));
    }

    // ---- drawing ----------------------------------------------------------------------------------------------

    private void Render()
    {
        if (frame == null || shotImage == null || magnifier == null) return;

        PixelRect? selection = ActiveRect() is { } s
            ? PixelRectMath.Intersect(VirtualScreen.ToBitmapRect(s, virtualBounds), bitmapBounds)
            : null;
        var cursorBitmap = VirtualScreen.ToBitmapPoint(cursor, virtualBounds);

        string size = selection is { } sel ? $"{sel.W}×{sel.H}" : "0×0";
        string label = $"x:{cursor.X} y:{cursor.Y} · {size}";
        var (boxW, boxH) = magnifier.Measure(label);
        var boxArea = VirtualScreen.ToBitmapRect(MonitorAt(cursor), virtualBounds);
        var box = MagnifierPlacement.Place(cursorBitmap, boxArea, boxW, boxH);

        var damage = new List<PixelRect>();
        if (fullRedraw)
        {
            damage.Add(bitmapBounds);
        }
        else
        {
            if (selection != lastSelection) AddSelectionDamage(damage, lastSelection, selection);
            if (lastMagnifier is { } old) damage.Add(PixelRectMath.Inflate(old, 1));
            damage.Add(PixelRectMath.Inflate(box, 1));
        }

        var clips = damage.Select(d => PixelRectMath.Intersect(d, bitmapBounds)).OfType<PixelRect>().ToList();
        if (clips.Count > 0)
        {
            frame.Lock();
            try
            {
                using var surface = BitmapInterop.CreateSurface(frame);
                var canvas = surface.Canvas;
                canvas.Save();
                var builder = new SKPathBuilder();
                foreach (var c in clips) builder.AddRect(SKRect.Create(c.X, c.Y, c.W, c.H));
                using (var clip = builder.Detach())
                    canvas.ClipPath(clip);
                builder.Dispose();

                DrawScene(canvas, selection);
                magnifier.Draw(canvas, shotImage, cursorBitmap, box, label);
                canvas.Restore();

                foreach (var c in clips) frame.AddDirtyRect(new Int32Rect(c.X, c.Y, c.W, c.H));
            }
            finally
            {
                frame.Unlock();
            }
        }

        lastSelection = selection;
        lastMagnifier = box;
        fullRedraw = false;
        dirty = false;
    }

    /// <summary>Frozen picture, dimmed, with the picked area undimmed and outlined in the accent colour.</summary>
    private void DrawScene(SKCanvas canvas, PixelRect? selection)
    {
        var sampling = new SKSamplingOptions();
        canvas.DrawImage(shotImage!, 0, 0, sampling, null);
        using (var dim = new SKPaint { Color = new SKColor(0, 0, 0, DimAlpha) })
            canvas.DrawRect(SKRect.Create(0, 0, bitmapBounds.W, bitmapBounds.H), dim);

        if (selection is not { } r) return;
        canvas.Save();
        canvas.ClipRect(SKRect.Create(r.X, r.Y, r.W, r.H));
        canvas.DrawImage(shotImage!, 0, 0, sampling, null);
        canvas.Restore();

        // Accent line hugging the area from outside, plus a thin white line outside it so it stays visible on dark content.
        // Where the outside would be cut off (area touches the screen edge, e.g. a maximised window) it is drawn inside instead.
        using var accentLine = new SKPaint { Color = accent, IsStroke = true, StrokeWidth = 2 };
        using var whiteLine = new SKPaint { Color = SKColors.White, IsStroke = true, StrokeWidth = 1 };
        float d = NeedsInsetOutline(r) ? -1 : 1; // +1 grows the outline outwards, -1 moves it inwards
        canvas.DrawRect(SKRect.Create(r.X - d, r.Y - d, r.W + 2 * d, r.H + 2 * d), accentLine);
        canvas.DrawRect(SKRect.Create(r.X - 2.5f * d, r.Y - 2.5f * d, r.W + 5 * d, r.H + 5 * d), whiteLine);
    }

    /// <summary>Everything that looks different after the selection changed from <paramref name="before"/> to <paramref name="after"/>.</summary>
    private bool NeedsInsetOutline(PixelRect r)
    {
        var outer = PixelRectMath.Inflate(r, 3);
        return PixelRectMath.Intersect(outer, bitmapBounds) != outer;
    }

    private void AddSelectionDamage(List<PixelRect> damage, PixelRect? before, PixelRect? after)
    {
        const int ring = 3; // outline thickness around the area
        foreach (var r in new[] { before, after })
        {
            if (r is not { } x) continue;
            damage.AddRange(PixelRectMath.Subtract(PixelRectMath.Inflate(x, ring), x));
            if (NeedsInsetOutline(x)) damage.Add(x); // the outline lies inside the area, which may otherwise be unchanged
        }

        if (before is { } b && after is { } a)
        {
            damage.AddRange(PixelRectMath.Subtract(b, a));
            damage.AddRange(PixelRectMath.Subtract(a, b));
        }
        else if (before is { } onlyBefore) damage.Add(onlyBefore);
        else if (after is { } onlyAfter) damage.Add(onlyAfter);
    }

    private PixelRect? MonitorContaining(PixelPoint p)
        => PixelRectMath.FirstContaining(monitors.Select(m => m.Bounds).ToList(), p);

    private PixelRect MonitorAt(PixelPoint p) => MonitorContaining(p) ?? virtualBounds;
}
