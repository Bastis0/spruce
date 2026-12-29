using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using PixelPoint = Spruce.Core.Geometry.PixelPoint;
using Rect = Avalonia.Rect;
using Size = Avalonia.Size;
using PixelRect = Spruce.Core.Geometry.PixelRect;
using Point = Avalonia.Point;

namespace Spruce.Linux.Capture;

/// <summary>One monitor of the overlay: its part of the frozen picture, dimmed, with selection, crosshair and magnifier.</summary>
internal sealed class OverlayView : Control, IDisposable
{
    private static readonly SKColor AccentSk = new(0x1F, 0x5C, 0x3A);
    private static readonly IBrush Dim = new SolidColorBrush(Colors.Black, 115 / 255.0); // as in the Windows overlay
    private static readonly IPen SelectionPen = new Pen(new SolidColorBrush(Color.Parse("#2E7D52")), 2);
    private static readonly IPen CrosshairPen = new Pen(new SolidColorBrush(Colors.White, 0.55), 1);

    private readonly SKImage shot;
    private readonly Bitmap picture;
    private readonly OverlayState state;
    private readonly MagnifierView magnifier = new(AccentSk);
    private bool pointerHere;

    /// <summary>Picking a colour: nothing is dimmed (colours stay true), a click chooses one pixel.</summary>
    private readonly SKBitmap? colors;

    public OverlayView(SKImage shot, PixelRect part, bool pickColor = false)
    {
        this.shot = shot;
        if (pickColor) colors = SKBitmap.FromImage(shot);
        state = new OverlayState(part);
        using var piece = new SKBitmap(part.W, part.H);
        using (var canvas = new SKCanvas(piece))
            canvas.DrawImage(shot, SKRect.Create(part.X, part.Y, part.W, part.H), SKRect.Create(part.W, part.H), new SKSamplingOptions(SKFilterMode.Nearest), null);
        picture = SkiaBitmaps.ToAvalonia(piece);
        Cursor = new Cursor(StandardCursorType.Cross);
    }

    /// <summary>The chosen rectangle in image pixels, or null for cancel.</summary>
    public event Action<PixelRect?>? Finished;

    private PixelPoint Pixel(Point p) => OverlayMapping.ToImagePoint(p.X, p.Y, Bounds.Width, Bounds.Height, state.Part);

    public override void Render(DrawingContext context)
    {
        var all = new Rect(Bounds.Size);
        context.DrawImage(picture, all);
        if (colors is null) context.FillRectangle(Dim, all);
        var part = state.Part;
        double fx = Bounds.Width / part.W, fy = Bounds.Height / part.H;

        var selected = colors is null && state.Dragging && state.Active != part;
        if (selected)
        {
            var s = state.Active;
            var source = new Rect(s.X - part.X, s.Y - part.Y, s.W, s.H);
            var target = new Rect(source.X * fx, source.Y * fy, source.Width * fx, source.Height * fy);
            context.DrawImage(picture, source, target);
            context.DrawRectangle(SelectionPen, target);
        }
        if (!pointerHere) return;

        var cursor = state.Cursor;
        double x = (cursor.X - part.X + 0.5) * fx, y = (cursor.Y - part.Y + 0.5) * fy;
        context.DrawLine(CrosshairPen, new Point(0, y), new Point(Bounds.Width, y));
        context.DrawLine(CrosshairPen, new Point(x, 0), new Point(x, Bounds.Height));
        DrawMagnifier(context, cursor, selected ? state.Active : null, new Point(x, y));
    }

    /// <summary>Placed and sized in window units: the window may show the picture scaled down, the panel must stay readable.</summary>
    private void DrawMagnifier(DrawingContext context, PixelPoint cursor, PixelRect? selection, Point onScreen)
    {
        var size = selection is { } s ? $"{s.W}×{s.H}" : "0×0";
        var label = colors is null ? $"x:{cursor.X} y:{cursor.Y} · {size}" : $"{PixelColor.HexAt(colors, cursor.X, cursor.Y)}   x:{cursor.X} y:{cursor.Y}";
        var (width, height) = magnifier.Measure(label);
        var box = MagnifierPlacement.Place(new PixelPoint((int)onScreen.X, (int)onScreen.Y),
            new PixelRect(0, 0, (int)Bounds.Width, (int)Bounds.Height), width, height);

        using var panel = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(panel))
        {
            canvas.Clear(SKColors.Transparent);
            magnifier.Draw(canvas, shot, cursor, new PixelRect(0, 0, width, height), label);
        }
        using var image = SkiaBitmaps.ToAvalonia(panel);
        context.DrawImage(image, new Rect(box.X, box.Y, width, height));
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        pointerHere = true;
        state.Move(Pixel(e.GetPosition(this)));
        (TopLevel.GetTopLevel(this) as Window)?.Activate(); // the keys belong to the monitor under the mouse
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        pointerHere = state.Dragging;
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        pointerHere = true;
        state.Move(Pixel(e.GetPosition(this)));
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsRightButtonPressed) Finished?.Invoke(null);
        else if (point.Properties.IsLeftButtonPressed)
        {
            pointerHere = true;
            state.Press(Pixel(point.Position));
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left || !state.Dragging) return;
        var released = state.Release(Pixel(e.GetPosition(this)));
        Finished?.Invoke(colors is null ? released : new PixelRect(state.Cursor.X, state.Cursor.Y, 1, 1));
    }

    /// <summary>Esc, Enter and the arrow keys (Shift = 10 pixels), forwarded by the window.</summary>
    public bool HandleKey(Key key, KeyModifiers modifiers)
    {
        int step = modifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1;
        switch (key)
        {
            case Key.Escape: Finished?.Invoke(null); return true;
            case Key.Enter: Finished?.Invoke(colors is null ? state.Active : new PixelRect(state.Cursor.X, state.Cursor.Y, 1, 1)); return true;
            case Key.Left: state.Nudge(-step, 0); break;
            case Key.Right: state.Nudge(step, 0); break;
            case Key.Up: state.Nudge(0, -step); break;
            case Key.Down: state.Nudge(0, step); break;
            default: return false;
        }
        pointerHere = true;
        InvalidateVisual();
        return true;
    }

#if DEBUG
    /// <summary>For the screenless check: a drag from <paramref name="from"/> to <paramref name="to"/> that is still held.</summary>
    internal void Simulate(PixelPoint from, PixelPoint to)
    {
        pointerHere = true;
        state.Press(from);
        state.Move(to);
    }
#endif

    public void Dispose()
    {
        picture.Dispose();
        magnifier.Dispose();
        colors?.Dispose();
    }
}
