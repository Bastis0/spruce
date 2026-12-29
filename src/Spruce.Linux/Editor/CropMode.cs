using Avalonia.Input;
using System;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Spruce.Core.Annotations;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.Linux.Editor;

/// <summary>
/// "Zuschneiden": a frame with eight handles over the canvas, initially the whole current picture. Drag a handle to resize,
/// drag inside to move, drag outside to draw a new frame; Shift keeps the aspect ratio, the arrow keys nudge. Enter (or the
/// strip's button) confirms with <see cref="CropOperation.Apply"/> as ONE undo step, Esc cancels. Everything outside the frame
/// is dimmed. Coordinates are image pixels of the current (already cropped) picture, which is what Apply expects.
/// </summary>
public sealed class CropMode : ICanvasMode
{
    [Flags]
    private enum Edges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    private enum Drag { None, Move, Resize, Draw }

    private const double HandleSize = 9;
    private const double LabelGap = 6;

    private static readonly ImmutableSolidColorBrush DimBrush = new(Color.FromArgb(120, 0, 0, 0));
    private static readonly ImmutableSolidColorBrush ThirdsBrush = new(Color.FromArgb(110, 255, 255, 255));
    private static readonly ImmutableSolidColorBrush LabelBackground = new(Color.FromArgb(220, 0x1C, 0x1F, 0x1D));
    private static readonly ImmutableSolidColorBrush AccentBrush = new(Color.FromRgb(0x1F, 0x5C, 0x3A));
    private static readonly IPen AccentPen = new ImmutablePen(AccentBrush, 2);
    private static readonly IPen WhitePen = new ImmutablePen(Brushes.White, 1);
    private static readonly IPen ThirdsPen = new ImmutablePen(ThirdsBrush, 1);
    private static readonly IPen HandlePen = new ImmutablePen(AccentBrush, 1);

    private EditorViewModel? vm;
    private int width, height; // the picture the frame lives in
    private int left, top, right, bottom; // the frame; right and bottom are exclusive
    private int startLeft, startTop, startRight, startBottom; // the frame when the drag began
    private Drag drag;
    private Edges edges;
    private CorePoint press;
    private StandardCursorType cursor = StandardCursorType.Cross;

    /// <summary>True from <see cref="Begin"/> until the mode is confirmed or cancelled.</summary>
    public bool IsActive => vm is not null;

    /// <summary>The frame in image pixels.</summary>
    public CropRect Frame => new(left, top, right - left, bottom - top);

    public StandardCursorType Cursor => cursor;

    /// <summary>Starts the mode on <paramref name="viewModel"/>: the frame is the whole current picture.</summary>
    public void Begin(EditorViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        vm = viewModel;
        width = viewModel.ImageWidth;
        height = viewModel.ImageHeight;
        (left, top, right, bottom) = (0, 0, width, height);
        drag = Drag.None;
        cursor = StandardCursorType.Cross;
        viewModel.BeginCanvasMode(this);
    }

    /// <summary>
    /// Applies the frame as one undo step and leaves the mode. A frame covering the whole picture changes nothing; a frame
    /// smaller than 1 × 1 px is refused and the mode stays so the user can fix it.
    /// </summary>
    public void Confirm()
    {
        if (vm is not { } model) return;
        var frame = Frame;
        if (frame.W < 1 || frame.H < 1)
        {
            model.StatusMessage = "Der Zuschnitt ist zu klein – mindestens 1 × 1 Pixel.";
            return;
        }
        var wholePicture = frame.X == 0 && frame.Y == 0 && frame.W == width && frame.H == height;
        if (!wholePicture && model.Mutate(d => CropOperation.Apply(d, frame)))
            model.StatusMessage = $"Zugeschnitten auf {frame.W} × {frame.H} px";
        Finish();
    }

    public void Cancel() => Finish();

    private void Finish()
    {
        var model = vm;
        vm = null;
        drag = Drag.None;
        model?.EndCanvasMode(this);
    }

    // ---- mouse ------------------------------------------------------------------------------------------

    public void OnPress(CorePoint p)
    {
        if (vm is null) return;
        press = p;
        (startLeft, startTop, startRight, startBottom) = (left, top, right, bottom);
        var hit = HitHandle(p);
        if (hit != Edges.None)
        {
            drag = Drag.Resize;
            edges = hit;
        }
        else if (Inside(p))
        {
            drag = Drag.Move;
        }
        else
        {
            drag = Drag.Draw;
            var anchor = ClampToPicture(p);
            (left, top, right, bottom) = (anchor.X, anchor.Y, anchor.X, anchor.Y);
            vm.RedrawOverlay();
        }
    }

    public void OnMove(CorePoint p)
    {
        if (vm is null) return;
        if (drag == Drag.None)
        {
            cursor = CursorFor(HitHandle(p), Inside(p));
            return;
        }

        var keepAspect = (EditorInput.Modifiers & KeyModifiers.Shift) != 0;
        switch (drag)
        {
            case Drag.Move:
                var w = startRight - startLeft;
                var h = startBottom - startTop;
                left = Math.Clamp(startLeft + (int)Math.Round(p.X - press.X), 0, width - w);
                top = Math.Clamp(startTop + (int)Math.Round(p.Y - press.Y), 0, height - h);
                right = left + w;
                bottom = top + h;
                break;
            case Drag.Resize:
                Resize(p, keepAspect);
                break;
            case Drag.Draw:
                DrawNew(p, keepAspect);
                break;
        }
        vm.RedrawOverlay();
    }

    public void OnRelease(CorePoint p)
    {
        if (drag == Drag.None) return;
        // a click outside that never became a frame leaves the old frame in place
        if (drag == Drag.Draw && (right - left < 1 || bottom - top < 1))
            (left, top, right, bottom) = (startLeft, startTop, startRight, startBottom);
        drag = Drag.None;
        vm?.RedrawOverlay();
    }

    private void Resize(CorePoint p, bool keepAspect)
    {
        (left, top, right, bottom) = (startLeft, startTop, startRight, startBottom);
        var horizontal = edges & (Edges.Left | Edges.Right);
        var vertical = edges & (Edges.Top | Edges.Bottom);

        if (!keepAspect)
        {
            if (horizontal == Edges.Left) left = Math.Clamp((int)Math.Round(p.X), 0, startRight - 1);
            if (horizontal == Edges.Right) right = Math.Clamp((int)Math.Round(p.X), startLeft + 1, width);
            if (vertical == Edges.Top) top = Math.Clamp((int)Math.Round(p.Y), 0, startBottom - 1);
            if (vertical == Edges.Bottom) bottom = Math.Clamp((int)Math.Round(p.Y), startTop + 1, height);
            return;
        }

        var aspect = (startRight - startLeft) / (double)(startBottom - startTop);
        if (horizontal != Edges.None && vertical != Edges.None)
        {
            var anchorX = horizontal == Edges.Left ? startRight : startLeft;
            var anchorY = vertical == Edges.Top ? startBottom : startTop;
            FitCorner(anchorX, anchorY, horizontal == Edges.Left ? -1 : 1, vertical == Edges.Top ? -1 : 1, p, aspect, minSize: 1);
        }
        else if (horizontal != Edges.None)
        {
            // a side handle: the other dimension follows around the frame's centre
            var fixedX = horizontal == Edges.Left ? startRight : startLeft;
            var sign = horizontal == Edges.Left ? -1 : 1;
            var centre = (startTop + startBottom) / 2.0;
            var maxHeight = 2 * Math.Min(centre, height - centre);
            var wanted = Math.Min(sign * (p.X - fixedX), sign < 0 ? fixedX : width - fixedX);
            var newWidth = Math.Max(1, (int)Math.Round(Math.Min(wanted, maxHeight * aspect)));
            var newHeight = Math.Clamp((int)Math.Round(newWidth / aspect), 1, height);
            top = Math.Clamp((int)Math.Round(centre - newHeight / 2.0), 0, height - newHeight);
            bottom = top + newHeight;
            (left, right) = sign < 0 ? (fixedX - newWidth, fixedX) : (fixedX, fixedX + newWidth);
        }
        else
        {
            var fixedY = vertical == Edges.Top ? startBottom : startTop;
            var sign = vertical == Edges.Top ? -1 : 1;
            var centre = (startLeft + startRight) / 2.0;
            var maxWidth = 2 * Math.Min(centre, width - centre);
            var wanted = Math.Min(sign * (p.Y - fixedY), sign < 0 ? fixedY : height - fixedY);
            var newHeight = Math.Max(1, (int)Math.Round(Math.Min(wanted, maxWidth / aspect)));
            var newWidth = Math.Clamp((int)Math.Round(newHeight * aspect), 1, width);
            left = Math.Clamp((int)Math.Round(centre - newWidth / 2.0), 0, width - newWidth);
            right = left + newWidth;
            (top, bottom) = sign < 0 ? (fixedY - newHeight, fixedY) : (fixedY, fixedY + newHeight);
        }
    }

    /// <summary>A new frame from the pressed point to the pointer; with Shift it takes the aspect ratio of the frame that was there.</summary>
    private void DrawNew(CorePoint p, bool keepAspect)
    {
        var anchor = ClampToPicture(press);
        if (keepAspect)
        {
            var aspect = (startRight - startLeft) / (double)Math.Max(1, startBottom - startTop);
            FitCorner(anchor.X, anchor.Y, p.X >= anchor.X ? 1 : -1, p.Y >= anchor.Y ? 1 : -1, p, aspect, minSize: 0);
            return;
        }
        var now = ClampToPicture(p);
        (left, right) = (Math.Min(anchor.X, now.X), Math.Max(anchor.X, now.X));
        (top, bottom) = (Math.Min(anchor.Y, now.Y), Math.Max(anchor.Y, now.Y));
    }

    /// <summary>
    /// A frame with one fixed corner (<paramref name="ax"/>, <paramref name="ay"/>) that grows towards the pointer in the
    /// direction (<paramref name="sx"/>, <paramref name="sy"/>), keeps the aspect ratio and stays inside the picture.
    /// </summary>
    private void FitCorner(int ax, int ay, int sx, int sy, CorePoint p, double aspect, int minSize)
    {
        var availableX = sx < 0 ? ax : width - ax;
        var availableY = sy < 0 ? ay : height - ay;
        var dx = Math.Clamp(sx * (p.X - ax), 0, availableX);
        var dy = Math.Clamp(sy * (p.Y - ay), 0, availableY);
        var w = (int)Math.Round(Math.Min(dx, dy * aspect));
        if (w < minSize) w = minSize;
        var h = (int)Math.Round(w / aspect);
        if (h < minSize) h = minSize;
        (left, right) = sx < 0 ? (ax - w, ax) : (ax, ax + w);
        (top, bottom) = sy < 0 ? (ay - h, ay) : (ay, ay + h);
    }

    // ---- keys -------------------------------------------------------------------------------------------

    public bool OnKeyDown(Key key, KeyModifiers modifiers)
    {
        switch (key)
        {
            case Key.Enter or Key.Return:
                Confirm();
                return true;
            case Key.Escape:
                Cancel();
                return true;
            case Key.Left or Key.Right or Key.Up or Key.Down:
                if (vm is null) return true;
                var step = (modifiers & KeyModifiers.Shift) != 0 ? 10 : 1;
                Nudge(key == Key.Left ? -step : key == Key.Right ? step : 0, key == Key.Up ? -step : key == Key.Down ? step : 0);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Moves the whole frame, never out of the picture.</summary>
    public void Nudge(int dx, int dy)
    {
        if (vm is null) return;
        var w = right - left;
        var h = bottom - top;
        left = Math.Clamp(left + dx, 0, width - w);
        top = Math.Clamp(top + dy, 0, height - h);
        right = left + w;
        bottom = top + h;
        vm.RedrawOverlay();
    }

    // ---- hit testing ------------------------------------------------------------------------------------

    private bool Inside(CorePoint p) => p.X >= left && p.X < right && p.Y >= top && p.Y < bottom;

    private (int X, int Y) ClampToPicture(CorePoint p) =>
        (Math.Clamp((int)Math.Round(p.X), 0, width), Math.Clamp((int)Math.Round(p.Y), 0, height));

    /// <summary>The handle under the point: corners win over side handles.</summary>
    private Edges HitHandle(CorePoint p)
    {
        var tolerance = vm?.HandleTolerance ?? 8;
        var centreX = (left + right) / 2.0;
        var centreY = (top + bottom) / 2.0;
        (double X, double Y, Edges Edges)[] handles =
        [
            (left, top, Edges.Left | Edges.Top), (right, top, Edges.Right | Edges.Top),
            (left, bottom, Edges.Left | Edges.Bottom), (right, bottom, Edges.Right | Edges.Bottom),
            (centreX, top, Edges.Top), (centreX, bottom, Edges.Bottom),
            (left, centreY, Edges.Left), (right, centreY, Edges.Right),
        ];
        foreach (var (x, y, hitEdges) in handles)
            if (Math.Abs(p.X - x) <= tolerance && Math.Abs(p.Y - y) <= tolerance) return hitEdges;
        return Edges.None;
    }

    private static StandardCursorType CursorFor(Edges hit, bool inside) => hit switch
    {
        Edges.Left or Edges.Right => StandardCursorType.SizeWestEast,
        Edges.Top or Edges.Bottom => StandardCursorType.SizeNorthSouth,
        Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => StandardCursorType.TopLeftCorner,
        Edges.Right | Edges.Top or Edges.Left | Edges.Bottom => StandardCursorType.TopRightCorner,
        _ => inside ? StandardCursorType.SizeAll : StandardCursorType.Cross,
    };

    // ---- drawing ----------------------------------------------------------------------------------------

    public void Draw(DrawingContext dc, CanvasDrawContext context)
    {
        var imageRect = new Rect(context.ToView(new CorePoint(0, 0)), context.ToView(new CorePoint(width, height)));
        var frame = new Rect(context.ToView(new CorePoint(left, top)), context.ToView(new CorePoint(right, bottom)));

        // dim everything outside the frame
        dc.DrawRectangle(DimBrush, null, new Rect(imageRect.Left, imageRect.Top, imageRect.Width, Math.Max(0, frame.Top - imageRect.Top)));
        dc.DrawRectangle(DimBrush, null, new Rect(imageRect.Left, frame.Bottom, imageRect.Width, Math.Max(0, imageRect.Bottom - frame.Bottom)));
        dc.DrawRectangle(DimBrush, null, new Rect(imageRect.Left, frame.Top, Math.Max(0, frame.Left - imageRect.Left), frame.Height));
        dc.DrawRectangle(DimBrush, null, new Rect(frame.Right, frame.Top, Math.Max(0, imageRect.Right - frame.Right), frame.Height));

        if (frame.Width > 3 && frame.Height > 3)
        {
            for (var i = 1; i <= 2; i++)
            {
                dc.DrawLine(ThirdsPen, new Point(frame.Left + frame.Width * i / 3, frame.Top), new Point(frame.Left + frame.Width * i / 3, frame.Bottom));
                dc.DrawLine(ThirdsPen, new Point(frame.Left, frame.Top + frame.Height * i / 3), new Point(frame.Right, frame.Top + frame.Height * i / 3));
            }
        }
        dc.DrawRectangle(null, AccentPen, frame);
        dc.DrawRectangle(null, WhitePen, new Rect(frame.X - 1.5, frame.Y - 1.5, frame.Width + 3, frame.Height + 3));

        foreach (var point in HandlePoints(frame))
            dc.DrawRectangle(Brushes.White, HandlePen, new Rect(point.X - HandleSize / 2, point.Y - HandleSize / 2, HandleSize, HandleSize));

        DrawLabel(dc, context, frame);
    }

    private static Point[] HandlePoints(Rect f) =>
    [
        f.TopLeft, new Point(f.Left + f.Width / 2, f.Top), f.TopRight,
        new Point(f.Left, f.Top + f.Height / 2), new Point(f.Right, f.Top + f.Height / 2),
        f.BottomLeft, new Point(f.Left + f.Width / 2, f.Bottom), f.BottomRight,
    ];

    /// <summary>"B × H" above the frame's top left corner, or inside it when the frame touches the top of the view.</summary>
    private void DrawLabel(DrawingContext dc, CanvasDrawContext context, Rect frame)
    {
        var text = new FormattedText($"{right - left} × {bottom - top}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 12, Brushes.White);
        var box = new Size(text.Width + 12, text.Height + 6);
        var y = frame.Top - box.Height - LabelGap;
        if (y < 2) y = frame.Top + LabelGap;
        var x = Math.Clamp(frame.Left, 2, Math.Max(2, context.ViewSize.Width - box.Width - 2));
        dc.DrawRectangle(LabelBackground, null, new Rect(x, y, box.Width, box.Height), 3, 3);
        dc.DrawText(text, new Point(x + 6, y + 3));
    }


}
