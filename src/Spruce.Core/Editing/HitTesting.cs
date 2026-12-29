using Spruce.Core.Annotations;
using Spruce.Core.Geometry;

namespace Spruce.Core.Editing;

/// <summary>A grip on a selected object. <see cref="Rotate"/> sits above the top edge, the rest on edges, corners and ends.</summary>
public enum Handle { None, TopLeft, Top, TopRight, Right, BottomRight, Bottom, BottomLeft, Left, Start, End, Tail, Rotate }

/// <summary>
/// Picking and grip positions for annotation objects. All points are image coordinates (the canvas converts mouse
/// positions first). Objects rotate around their center, exactly as the painters draw them; objects that never rotate
/// (see <see cref="CanRotate"/>) ignore <see cref="AnnotationObject.RotationDegrees"/>.
/// </summary>
public static class HitTesting
{
    /// <summary>Distance of the rotate grip above the top edge, in image pixels.</summary>
    public const double DefaultRotateOffset = 24;

    private const int CurveSamples = 24;

    /// <summary>Largest reach of a step's grips as a share of its size: the middle of the circle always moves the step, whatever the zoom.</summary>
    private const double StepGripReach = 0.35;

    public static bool CanRotate(AnnotationObject obj) =>
        obj is ArrowObject or LineObject or RectObject or EllipseObject or TextObject or CalloutObject or HighlightObject or FreehandObject;

    /// <summary>The object drawn last that is hit at <paramref name="p"/>, or null.</summary>
    public static AnnotationObject? Topmost(AnnotationDocument doc, Point p, double tolerance)
    {
        for (var i = doc.Objects.Count - 1; i >= 0; i--)
            if (Hits(doc.Objects[i], p, tolerance)) return doc.Objects[i];
        return null;
    }

    public static bool Hits(AnnotationObject obj, Point p, double tolerance)
    {
        var q = ToLocal(obj, p);
        var halfWidth = Math.Max(obj.Width, 0) / 2;
        switch (obj)
        {
            case RectObject r:
                return HitsBox(r.Bounds, q, halfWidth, tolerance, IsFilled(r.Fill));
            case TextObject t:
                return Inflate(t.Bounds, tolerance).Contains(q);
            case HighlightObject h:
                return Inflate(h.Bounds, tolerance).Contains(q);
            case ObfuscateObject o:
                return Inflate(o.Bounds, tolerance).Contains(q);
            case RedactObject x:
                return Inflate(x.Bounds, tolerance).Contains(q);
            case EllipseObject e:
                return HitsEllipse(e.Bounds, q, halfWidth, tolerance, IsFilled(e.Fill));
            case CalloutObject c:
            {
                if (Inflate(c.Bounds, tolerance).Contains(q)) return true;
                var mid = new Point(c.Bounds.X + c.Bounds.W / 2, c.Bounds.Y + c.Bounds.H / 2);
                return DistanceToSegment(q, mid, c.Tail) <= tolerance + 3; // the tail wedge is narrow, so it gets some slack
            }
            case StepObject s:
                return Distance(q, s.At) <= Math.Max(s.Size, 1) / 2 + tolerance;
            case ArrowObject a:
                return HitsPolyline(q, a.Curved ? Curve(a.From, a.To) : [a.From, a.To], halfWidth + tolerance);
            case LineObject l:
                return HitsPolyline(q, [l.From, l.To], halfWidth + tolerance);
            case FreehandObject f:
            {
                if (f.Points.Count == 0) return false;
                var points = f.Closed && f.Points.Count > 2 ? [.. f.Points, f.Points[0]] : f.Points;
                return HitsPolyline(q, points, Math.Max(halfWidth, 0.5) + tolerance);
            }
            case MagnifierObject m:
                return Inflate(m.TargetBounds, tolerance).Contains(q) || HitsBox(m.SourceBounds, q, 0, tolerance, false);
            default:
                return false;
        }
    }

    /// <summary>The grip at <paramref name="p"/>, or null. Size grips win over the rotate grip where they overlap.</summary>
    public static Handle? HandleAt(AnnotationObject obj, Point p, double tolerance, double rotateOffset = DefaultRotateOffset) =>
        HandleAt(HandlesOf(obj, rotateOffset), p, obj is StepObject s ? Math.Min(tolerance, s.Size * StepGripReach) : tolerance);

    /// <summary>Same for the source frame of a magnifier (see <see cref="SourceHandlesOf"/>).</summary>
    public static Handle? SourceHandleAt(MagnifierObject m, Point p, double tolerance) =>
        HandleAt(SourceHandlesOf(m), p, tolerance);

    private static Handle? HandleAt(IReadOnlyList<(Handle Handle, Point Position)> handles, Point p, double tolerance)
    {
        Handle? best = null;
        var bestDistance = double.MaxValue;
        foreach (var (handle, position) in handles)
        {
            var d = Distance(p, position);
            if (d > tolerance) continue;
            if (handle == Handle.Rotate && best is not null) continue;
            if (d < bestDistance || best == Handle.Rotate)
            {
                best = handle;
                bestDistance = d;
            }
        }
        return best;
    }

    /// <summary>
    /// Grip positions in image space (rotation applied). Rectangle-like objects: 8 size grips; Arrow/Line: Start and End;
    /// Callout: 8 plus Tail; Magnifier: 8 on the target box (the source box has <see cref="SourceHandlesOf"/>);
    /// Step: the 4 corners (it only scales evenly); Freehand: only Rotate. <see cref="Handle.Rotate"/> is added for objects that can rotate.
    /// </summary>
    public static IReadOnlyList<(Handle Handle, Point Position)> HandlesOf(AnnotationObject obj, double rotateOffset = DefaultRotateOffset)
    {
        var local = new List<(Handle, Point)>();
        switch (obj)
        {
            case RectObject or EllipseObject or TextObject or HighlightObject or ObfuscateObject or RedactObject or MagnifierObject:
                AddBoxHandles(local, FrameOf(obj));
                break;
            case CalloutObject c:
                AddBoxHandles(local, c.Bounds);
                local.Add((Handle.Tail, c.Tail));
                break;
            case StepObject:
                AddBoxHandles(local, FrameOf(obj));
                local.RemoveAll(h => h.Item1 is Handle.Top or Handle.Right or Handle.Bottom or Handle.Left);
                break;
            case ArrowObject a:
                local.Add((Handle.Start, a.From));
                local.Add((Handle.End, a.To));
                break;
            case LineObject l:
                local.Add((Handle.Start, l.From));
                local.Add((Handle.End, l.To));
                break;
        }
        if (CanRotate(obj))
        {
            var frame = FrameOf(obj);
            local.Add((Handle.Rotate, new Point(frame.X + frame.W / 2, frame.Y - rotateOffset)));
        }
        return local.Select(h => (h.Item1, ToWorld(obj, h.Item2))).ToList();
    }

    /// <summary>The eight size grips of a magnifier's source box (the area that gets enlarged).</summary>
    public static IReadOnlyList<(Handle Handle, Point Position)> SourceHandlesOf(MagnifierObject m)
    {
        var list = new List<(Handle, Point)>();
        AddBoxHandles(list, m.SourceBounds);
        return list.Select(h => (h.Item1, h.Item2)).ToList();
    }

    /// <summary>
    /// The unrotated box the size grips sit on (no stroke width): the object's own rectangle, the bounding box of a
    /// line's or freehand stroke's points, the square around a step, the target box of a magnifier.
    /// </summary>
    public static Rect FrameOf(AnnotationObject obj) => obj switch
    {
        RectObject r => r.Bounds,
        EllipseObject e => e.Bounds,
        TextObject t => t.Bounds,
        HighlightObject h => h.Bounds,
        ObfuscateObject o => o.Bounds,
        RedactObject x => x.Bounds,
        CalloutObject c => c.Bounds,
        MagnifierObject m => m.TargetBounds,
        StepObject s => new Rect(s.At.X - s.Size / 2, s.At.Y - s.Size / 2, s.Size, s.Size),
        ArrowObject a => FromPoints([a.From, a.To]),
        LineObject l => FromPoints([l.From, l.To]),
        FreehandObject f => FromPoints(f.Points),
        _ => default,
    };

    /// <summary>Rotation pivot, the same point the painters use.</summary>
    public static Point CenterOf(AnnotationObject obj)
    {
        var f = FrameOf(obj);
        return new Point(f.X + f.W / 2, f.Y + f.H / 2);
    }

    /// <summary>Effective rotation: zero for objects that never rotate.</summary>
    public static double RotationOf(AnnotationObject obj) => CanRotate(obj) ? obj.RotationDegrees : 0;

    /// <summary>Axis-aligned bounds of the object as drawn: includes stroke width, arrow heads, a callout's tail, a magnifier's source box and rotation.</summary>
    public static Rect BoundsOf(AnnotationObject obj)
    {
        var halfWidth = Math.Max(obj.Width, 0) / 2;
        var points = new List<Point>();
        switch (obj)
        {
            case RectObject or EllipseObject:
                AddCorners(points, Inflate(FrameOf(obj), halfWidth));
                break;
            case CalloutObject c:
                AddCorners(points, Inflate(c.Bounds, halfWidth));
                points.Add(c.Tail);
                break;
            case ArrowObject a:
                AddCorners(points, Inflate(FrameOf(obj), halfWidth + HeadReach(a.Width, a.StartHead, a.EndHead)));
                if (a.Curved) points.AddRange(Curve(a.From, a.To));
                break;
            case LineObject l:
                AddCorners(points, Inflate(FrameOf(obj), halfWidth + HeadReach(l.Width, l.StartHead, l.EndHead)));
                break;
            case FreehandObject:
                AddCorners(points, Inflate(FrameOf(obj), Math.Max(halfWidth, 0.5)));
                break;
            case MagnifierObject m:
                AddCorners(points, Inflate(m.TargetBounds, halfWidth));
                AddCorners(points, m.SourceBounds);
                break;
            default:
                AddCorners(points, FrameOf(obj));
                break;
        }
        return FromPoints(points.Select(p => ToWorld(obj, p)).ToList());
    }

    /// <summary>Maps a point from the object's own (unrotated) frame to the image.</summary>
    public static Point ToWorld(AnnotationObject obj, Point local) => RotateAround(local, CenterOf(obj), RotationOf(obj));

    /// <summary>Maps an image point into the object's own (unrotated) frame.</summary>
    public static Point ToLocal(AnnotationObject obj, Point world) => RotateAround(world, CenterOf(obj), -RotationOf(obj));

    /// <summary>Rotates clockwise on screen (y points down) by <paramref name="degrees"/>.</summary>
    public static Point RotateAround(Point p, Point center, double degrees)
    {
        if (degrees == 0) return p;
        var rad = degrees * Math.PI / 180;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);
        var dx = p.X - center.X;
        var dy = p.Y - center.Y;
        return new Point(center.X + dx * cos - dy * sin, center.Y + dx * sin + dy * cos);
    }

    private static void AddBoxHandles(List<(Handle, Point)> list, Rect r)
    {
        double l = r.X, t = r.Y, right = r.X + r.W, b = r.Y + r.H, cx = r.X + r.W / 2, cy = r.Y + r.H / 2;
        list.Add((Handle.TopLeft, new Point(l, t)));
        list.Add((Handle.Top, new Point(cx, t)));
        list.Add((Handle.TopRight, new Point(right, t)));
        list.Add((Handle.Right, new Point(right, cy)));
        list.Add((Handle.BottomRight, new Point(right, b)));
        list.Add((Handle.Bottom, new Point(cx, b)));
        list.Add((Handle.BottomLeft, new Point(l, b)));
        list.Add((Handle.Left, new Point(l, cy)));
    }

    private static void AddCorners(List<Point> points, Rect r)
    {
        points.Add(new Point(r.X, r.Y));
        points.Add(new Point(r.X + r.W, r.Y));
        points.Add(new Point(r.X + r.W, r.Y + r.H));
        points.Add(new Point(r.X, r.Y + r.H));
    }

    private static double HeadReach(double width, ArrowHead start, ArrowHead end)
    {
        if (start == ArrowHead.None && end == ArrowHead.None) return 0;
        return Math.Max(12, width * 4) * 0.45; // half the head's base, see the arrow painter
    }

    private static Rect FromPoints(IReadOnlyList<Point> points)
    {
        if (points.Count == 0) return default;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in points)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }
        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    private static Rect Inflate(Rect r, double by) => new(r.X - by, r.Y - by, r.W + 2 * by, r.H + 2 * by);

    private static bool Contains(this Rect r, Point p) => p.X >= r.X && p.X <= r.X + r.W && p.Y >= r.Y && p.Y <= r.Y + r.H;

    private static bool IsFilled(string? fill) => !string.IsNullOrWhiteSpace(fill);

    private static bool HitsBox(Rect box, Point p, double halfWidth, double tolerance, bool filled)
    {
        var reach = halfWidth + tolerance;
        if (!Inflate(box, reach).Contains(p)) return false;
        if (filled) return true;
        var inner = Inflate(box, -reach);
        return inner.W <= 0 || inner.H <= 0 || !inner.Contains(p);
    }

    private static bool HitsEllipse(Rect box, Point p, double halfWidth, double tolerance, bool filled)
    {
        var reach = halfWidth + tolerance;
        var cx = box.X + box.W / 2;
        var cy = box.Y + box.H / 2;
        if (NormalizedDistance(p, cx, cy, box.W / 2 + reach, box.H / 2 + reach) > 1) return false;
        if (filled) return true;
        var rx = box.W / 2 - reach;
        var ry = box.H / 2 - reach;
        return rx <= 0 || ry <= 0 || NormalizedDistance(p, cx, cy, rx, ry) >= 1;
    }

    private static double NormalizedDistance(Point p, double cx, double cy, double rx, double ry)
    {
        var nx = (p.X - cx) / rx;
        var ny = (p.Y - cy) / ry;
        return nx * nx + ny * ny;
    }

    private static bool HitsPolyline(Point p, IReadOnlyList<Point> points, double reach)
    {
        if (points.Count == 1) return Distance(p, points[0]) <= reach;
        for (var i = 1; i < points.Count; i++)
            if (DistanceToSegment(p, points[i - 1], points[i]) <= reach) return true;
        return false;
    }

    /// <summary>The quadratic curve of a curved arrow, as the painter builds it, sampled into a polyline.</summary>
    private static List<Point> Curve(Point a, Point b)
    {
        var mid = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var control = new Point(mid.X - dy * 0.25, mid.Y + dx * 0.25);
        var points = new List<Point>(CurveSamples + 1);
        for (var i = 0; i <= CurveSamples; i++)
        {
            var t = (double)i / CurveSamples;
            var u = 1 - t;
            points.Add(new Point(u * u * a.X + 2 * u * t * control.X + t * t * b.X, u * u * a.Y + 2 * u * t * control.Y + t * t * b.Y));
        }
        return points;
    }

    private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static double DistanceToSegment(Point p, Point a, Point b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lengthSquared = dx * dx + dy * dy;
        if (lengthSquared < 1e-12) return Distance(p, a);
        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0, 1);
        return Distance(p, new Point(a.X + t * dx, a.Y + t * dy));
    }
}
