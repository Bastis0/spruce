namespace Spruce.Core.Geometry;

/// <summary>Which drawing aid shapes the end point of a line: none, Shift's 15 degree steps or Ctrl's horizontal/vertical lock.</summary>
public enum LineConstraint { None, Angle15, Axis }

/// <summary>Pure geometry of the drawing tools: Shift constraints, minimum sizes and the "too small to be a drawing" checks.</summary>
public static class DragGeometry
{
    public const double SnapDegrees = 15;

    /// <summary>A line shorter or a box thinner than this (image pixels) is invisible and never enters the document.</summary>
    public const double MinExtent = 2;

    public static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Ctrl (axis lock) wins over Shift (15 degree steps) when both are held.</summary>
    public static LineConstraint Constraint(bool shift, bool ctrl) =>
        ctrl ? LineConstraint.Axis : shift ? LineConstraint.Angle15 : LineConstraint.None;

    /// <summary>The end point of a line from <paramref name="from"/>, shaped by <paramref name="constraint"/>.</summary>
    public static Point EndPoint(Point from, Point to, LineConstraint constraint) => constraint switch
    {
        LineConstraint.Axis => AxisLock(from, to),
        LineConstraint.Angle15 => EndPoint(from, to, true),
        _ => to,
    };

    /// <summary>
    /// The end point moved onto the horizontal or vertical through <paramref name="from"/>, whichever axis is closer to
    /// <paramref name="to"/> (a tie is horizontal). The component along the axis stays, the other one is dropped.
    /// </summary>
    public static Point AxisLock(Point from, Point to) =>
        Math.Abs(to.X - from.X) >= Math.Abs(to.Y - from.Y) ? new Point(to.X, from.Y) : new Point(from.X, to.Y);

    /// <summary>The end point of a line from <paramref name="from"/>, turned to the nearest multiple of 15 degrees when <paramref name="snap"/> is set; the length stays.</summary>
    public static Point EndPoint(Point from, Point to, bool snap)
    {
        if (!snap) return to;
        double dx = to.X - from.X, dy = to.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-9) return to;
        var angle = Math.Round(Math.Atan2(dy, dx) * 180 / Math.PI / SnapDegrees) * SnapDegrees * Math.PI / 180;
        return new Point(from.X + Math.Cos(angle) * length, from.Y + Math.Sin(angle) * length);
    }

    /// <summary>The rectangle spanned by two corners (any drag direction); <paramref name="square"/> makes it as wide as high, growing away from the start.</summary>
    public static Rect Box(Point start, Point current, bool square)
    {
        double dx = current.X - start.X, dy = current.Y - start.Y;
        if (square)
        {
            var side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            dx = side * (dx < 0 ? -1 : 1);
            dy = side * (dy < 0 ? -1 : 1);
        }
        return new Rect(Math.Min(start.X, start.X + dx), Math.Min(start.Y, start.Y + dy), Math.Abs(dx), Math.Abs(dy));
    }

    /// <summary>The same rectangle, at least <paramref name="minW"/> x <paramref name="minH"/> large.</summary>
    public static Rect AtLeast(Rect r, double minW, double minH) => r with { W = Math.Max(r.W, minW), H = Math.Max(r.H, minH) };

    /// <summary>Moves the rectangle (not resizing it) so it lies inside the image where it fits.</summary>
    public static Rect ClampInside(Rect r, double imageWidth, double imageHeight) =>
        r with { X = Math.Max(0, Math.Min(r.X, imageWidth - r.W)), Y = Math.Max(0, Math.Min(r.Y, imageHeight - r.H)) };

    public static bool IsDegenerateLine(Point from, Point to) => Distance(from, to) < MinExtent;

    public static bool IsDegenerateBox(Rect r) => r.W < MinExtent || r.H < MinExtent;
}
