using Spruce.Core.Annotations;
using Spruce.Core.Geometry;

namespace Spruce.Core.Editing;

/// <summary>
/// Moves one grip of an object to a new image position. Pure and independent of any UI. Rotated objects keep the
/// opposite corner (or the other end) fixed on screen while the grip follows the pointer.
/// </summary>
public static class ObjectResize
{
    private const double MinSize = 1;

    public static void Apply(AnnotationObject obj, Handle handle, Point to)
    {
        if (handle == Handle.Rotate)
        {
            Rotate(obj, to);
            return;
        }

        switch (obj)
        {
            case RectObject r: r.Bounds = ResizeBox(r.Bounds, HitTesting.RotationOf(r), handle, to); break;
            case EllipseObject e: e.Bounds = ResizeBox(e.Bounds, HitTesting.RotationOf(e), handle, to); break;
            case TextObject t: t.Bounds = ResizeBox(t.Bounds, HitTesting.RotationOf(t), handle, to); break;
            case HighlightObject h: h.Bounds = ResizeBox(h.Bounds, HitTesting.RotationOf(h), handle, to); break;
            case ObfuscateObject o: o.Bounds = ResizeBox(o.Bounds, 0, handle, to); break;
            case RedactObject x: x.Bounds = ResizeBox(x.Bounds, 0, handle, to); break;
            case MagnifierObject m: m.TargetBounds = ResizeBox(m.TargetBounds, 0, handle, to); break;
            case CalloutObject c: ResizeCallout(c, handle, to); break;
            case ArrowObject a: (a.From, a.To) = MoveEnd(a, a.From, a.To, handle, to); break;
            case LineObject l: (l.From, l.To) = MoveEnd(l, l.From, l.To, handle, to); break;
            case StepObject s: ResizeStep(s, handle, to); break;
            // Freehand can only be moved and rotated, not resized.
        }
    }

    /// <summary>Resizes the source box of a magnifier (the target box is handled by <see cref="Apply"/>).</summary>
    public static void ApplySource(MagnifierObject m, Handle handle, Point to) =>
        m.SourceBounds = ResizeBox(m.SourceBounds, 0, handle, to);

    private static void Rotate(AnnotationObject obj, Point to)
    {
        if (!HitTesting.CanRotate(obj)) return;
        var c = HitTesting.CenterOf(obj);
        var dx = to.X - c.X;
        var dy = to.Y - c.Y;
        if (dx * dx + dy * dy < 1e-9) return;
        obj.RotationDegrees = Math.Atan2(dx, -dy) * 180 / Math.PI; // 0 = grip straight above the center
    }

    /// <summary>A step stays a circle around its spot: only the diameter follows the pointer, the center never moves.</summary>
    private static void ResizeStep(StepObject s, Handle handle, Point to)
    {
        if (handle is not (Handle.TopLeft or Handle.TopRight or Handle.BottomRight or Handle.BottomLeft)) return;
        var size = 2 * Math.Max(Math.Abs(to.X - s.At.X), Math.Abs(to.Y - s.At.Y));
        s.Size = Math.Clamp(Math.Round(size), StepObject.MinSize, StepObject.MaxSize);
    }

    private static void ResizeCallout(CalloutObject c, Handle handle, Point to)
    {
        var rotation = HitTesting.RotationOf(c);
        if (handle == Handle.Tail)
        {
            var center = HitTesting.CenterOf(c);
            c.Tail = HitTesting.RotateAround(to, center, -rotation);
            return;
        }
        var tailInWorld = HitTesting.ToWorld(c, c.Tail);
        c.Bounds = ResizeBox(c.Bounds, rotation, handle, to);
        c.Tail = HitTesting.ToLocal(c, tailInWorld); // the pointer tip stays where it was on screen
    }

    private static (Point From, Point To) MoveEnd(AnnotationObject obj, Point from, Point to, Handle handle, Point target)
    {
        if (handle is not (Handle.Start or Handle.End)) return (from, to);
        var rotation = HitTesting.RotationOf(obj);
        var oldCenter = new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2);
        var start = HitTesting.RotateAround(from, oldCenter, rotation);
        var end = HitTesting.RotateAround(to, oldCenter, rotation);
        if (handle == Handle.Start) start = target;
        else end = target;
        var newCenter = new Point((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        return (HitTesting.RotateAround(start, newCenter, -rotation), HitTesting.RotateAround(end, newCenter, -rotation));
    }

    private static Rect ResizeBox(Rect box, double rotation, Handle handle, Point to)
    {
        var center = new Point(box.X + box.W / 2, box.Y + box.H / 2);
        var p = HitTesting.RotateAround(to, center, -rotation);
        double left = box.X, top = box.Y, right = box.X + box.W, bottom = box.Y + box.H;

        var movesLeft = handle is Handle.TopLeft or Handle.Left or Handle.BottomLeft;
        var movesRight = handle is Handle.TopRight or Handle.Right or Handle.BottomRight;
        var movesTop = handle is Handle.TopLeft or Handle.Top or Handle.TopRight;
        var movesBottom = handle is Handle.BottomLeft or Handle.Bottom or Handle.BottomRight;
        if (!(movesLeft || movesRight || movesTop || movesBottom)) return box;

        if (movesLeft) left = p.X;
        if (movesRight) right = p.X;
        if (movesTop) top = p.Y;
        if (movesBottom) bottom = p.Y;

        if (left > right) (left, right) = (right, left);
        if (top > bottom) (top, bottom) = (bottom, top);
        if (right - left < MinSize)
        {
            if (movesLeft) left = right - MinSize;
            else right = left + MinSize;
        }
        if (bottom - top < MinSize)
        {
            if (movesTop) top = bottom - MinSize;
            else bottom = top + MinSize;
        }

        var result = new Rect(left, top, right - left, bottom - top);
        if (rotation == 0) return result;

        // The box rotates around its own center, so a new center in the old frame means a shifted center on screen.
        var newCenter = HitTesting.RotateAround(new Point(left + result.W / 2, top + result.H / 2), center, rotation);
        return new Rect(newCenter.X - result.W / 2, newCenter.Y - result.H / 2, result.W, result.H);
    }
}
