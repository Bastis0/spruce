using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering.Painters;

/// <summary>
/// Common frame for all shapes: opacity and shadow are applied to the whole object at once
/// (see <see cref="FramedPainter{T}"/>). Shapes only need to know their center and how to draw themselves.
/// </summary>
public abstract class ShapePainter<T> : FramedPainter<T> where T : AnnotationObject
{
    protected sealed override void Draw(SKCanvas canvas, T o, RenderContext ctx) => Draw(canvas, o);

    protected abstract void Draw(SKCanvas canvas, T o);

    protected static SKRect ToSk(Geometry.Rect r) => ObjectFrame.ToSk(r);
}

public sealed class RectPainter : ShapePainter<RectObject>
{
    protected override SKPoint Center(RectObject o) { var r = ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, RectObject o)
    {
        var rect = ToSk(o.Bounds);
        var radius = (float)Math.Max(o.CornerRadius, 0);
        if (o.Fill is not null)
        {
            using var fill = ShapePaints.Fill(o.Fill);
            canvas.DrawRoundRect(rect, radius, radius, fill);
        }
        if (o.Width > 0)
        {
            using var stroke = ShapePaints.Stroke(o);
            canvas.DrawRoundRect(rect, radius, radius, stroke);
        }
    }
}

public sealed class EllipsePainter : ShapePainter<EllipseObject>
{
    protected override SKPoint Center(EllipseObject o) { var r = ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, EllipseObject o)
    {
        var rect = ToSk(o.Bounds);
        if (o.Fill is not null)
        {
            using var fill = ShapePaints.Fill(o.Fill);
            canvas.DrawOval(rect, fill);
        }
        if (o.Width > 0)
        {
            using var stroke = ShapePaints.Stroke(o);
            canvas.DrawOval(rect, stroke);
        }
    }
}

public sealed class FreehandPainter : ShapePainter<FreehandObject>
{
    protected override SKPoint Center(FreehandObject o)
    {
        if (o.Points.Count == 0) return default;
        var minX = o.Points.Min(p => p.X); var maxX = o.Points.Max(p => p.X);
        var minY = o.Points.Min(p => p.Y); var maxY = o.Points.Max(p => p.Y);
        return new((float)((minX + maxX) / 2), (float)((minY + maxY) / 2));
    }

    protected override void Draw(SKCanvas canvas, FreehandObject o)
    {
        if (o.Points.Count == 0) return;
        if (o.Points.Count == 1)
        {
            // A single point is a round dot whose diameter is the stroke width.
            using var dot = ShapePaints.Fill(o.Color);
            canvas.DrawCircle((float)o.Points[0].X, (float)o.Points[0].Y, (float)Math.Max(o.Width, 1) / 2, dot);
            return;
        }
        using var builder = new SKPathBuilder();
        builder.MoveTo((float)o.Points[0].X, (float)o.Points[0].Y);
        for (var i = 1; i < o.Points.Count; i++)
            builder.LineTo((float)o.Points[i].X, (float)o.Points[i].Y);
        if (o.Closed) builder.Close();
        using var stroke = ShapePaints.Stroke(o);
        if (o.Dash == DashStyle.Solid) stroke.StrokeCap = SKStrokeCap.Round;
        using var built = builder.Detach();
        canvas.DrawPath(built, stroke);
    }
}

public sealed class LinePainter : ShapePainter<LineObject>
{
    protected override SKPoint Center(LineObject o) => LineStroke.Midpoint(o.From, o.To);

    protected override void Draw(SKCanvas canvas, LineObject o) =>
        LineStroke.Draw(canvas, o, o.From, o.To, o.StartHead, o.EndHead, curved: false);
}

public sealed class ArrowPainter : ShapePainter<ArrowObject>
{
    protected override SKPoint Center(ArrowObject o) => LineStroke.Midpoint(o.From, o.To);

    protected override void Draw(SKCanvas canvas, ArrowObject o) =>
        LineStroke.Draw(canvas, o, o.From, o.To, o.StartHead, o.EndHead, o.Curved);
}

/// <summary>Shared drawing of a straight or quadratic-curved stroke with optional end heads (Arrow and Line).</summary>
static class LineStroke
{
    public static SKPoint Midpoint(Geometry.Point a, Geometry.Point b) =>
        new((float)((a.X + b.X) / 2), (float)((a.Y + b.Y) / 2));

    static float HeadLength(double width) => (float)Math.Max(12, width * 4);

    static SKPoint Back(SKPoint p, SKPoint dir, float distance) => new(p.X - dir.X * distance, p.Y - dir.Y * distance);

    static SKPoint Normalize(SKPoint v)
    {
        var l = v.Length;
        return l < 0.0001f ? new SKPoint(1, 0) : new SKPoint(v.X / l, v.Y / l);
    }

    public static void Draw(SKCanvas canvas, AnnotationObject o, Geometry.Point from, Geometry.Point to,
        ArrowHead startHead, ArrowHead endHead, bool curved)
    {
        var a = new SKPoint((float)from.X, (float)from.Y);
        var b = new SKPoint((float)to.X, (float)to.Y);
        var delta = b - a;
        if (delta.Length < 0.001f) return;

        // Control point of the quadratic curve: offset perpendicular to the middle of the chord.
        var mid = new SKPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var control = curved ? new SKPoint(mid.X - delta.Y * 0.25f, mid.Y + delta.X * 0.25f) : mid;

        // Directions pointing outward at each end (along the tangent).
        var startDir = Normalize(a - control);
        var endDir = Normalize(b - control);

        // Filled heads cover the stroke end, so the stroke stops inside the head and does not poke through the tip.
        var len = HeadLength(o.Width);
        var lineStart = startHead == ArrowHead.Filled ? Back(a, startDir, len * 0.8f) : a;
        var lineEnd = endHead == ArrowHead.Filled ? Back(b, endDir, len * 0.8f) : b;

        using var builder = new SKPathBuilder();
        builder.MoveTo(lineStart);
        if (curved) builder.QuadTo(control, lineEnd);
        else builder.LineTo(lineEnd);
        using var stroke = ShapePaints.Stroke(o);
        using var built = builder.Detach();
        canvas.DrawPath(built, stroke);

        DrawHead(canvas, o, startHead, a, startDir);
        DrawHead(canvas, o, endHead, b, endDir);
    }

    static void DrawHead(SKCanvas canvas, AnnotationObject o, ArrowHead head, SKPoint tip, SKPoint dir)
    {
        if (head == ArrowHead.None) return;
        var len = HeadLength(o.Width);
        var half = len * 0.45f;
        var basePoint = new SKPoint(tip.X - dir.X * len, tip.Y - dir.Y * len);
        var perp = new SKPoint(-dir.Y, dir.X);
        var left = new SKPoint(basePoint.X + perp.X * half, basePoint.Y + perp.Y * half);
        var right = new SKPoint(basePoint.X - perp.X * half, basePoint.Y - perp.Y * half);

        using var builder = new SKPathBuilder();
        if (head == ArrowHead.Filled)
        {
            builder.MoveTo(tip); builder.LineTo(left); builder.LineTo(right); builder.Close();
            using var fill = ShapePaints.Fill(o.Color);
            using var filledHead = builder.Detach();
            canvas.DrawPath(filledHead, fill);
            return;
        }
        if (head == ArrowHead.Open)
        {
            builder.MoveTo(left); builder.LineTo(tip); builder.LineTo(right);
        }
        else // Line: a bar across the end
        {
            builder.MoveTo(new SKPoint(tip.X + perp.X * half, tip.Y + perp.Y * half));
            builder.LineTo(new SKPoint(tip.X - perp.X * half, tip.Y - perp.Y * half));
        }
        using var stroke = ShapePaints.Stroke(o, dashed: false);
        using var built = builder.Detach();
        canvas.DrawPath(built, stroke);
    }
}

/// <summary>Paints shared by all painters (color, width, dash style).</summary>
static class ShapePaints
{
    public static SKPaint Stroke(AnnotationObject o, bool dashed = true)
    {
        var w = (float)Math.Max(o.Width, 0.5);
        var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = w,
            Color = ColorParser.Parse(o.Color),
            StrokeJoin = SKStrokeJoin.Round,
        };
        if (dashed && o.Dash == DashStyle.Dashed)
            paint.PathEffect = SKPathEffect.CreateDash([w * 3, w * 2], 0);
        else if (dashed && o.Dash == DashStyle.Dotted)
        {
            paint.StrokeCap = SKStrokeCap.Round;
            paint.PathEffect = SKPathEffect.CreateDash([0.01f, w * 2], 0);
        }
        return paint;
    }

    public static SKPaint Fill(string color) =>
        new() { IsAntialias = true, Style = SKPaintStyle.Fill, Color = ColorParser.Parse(color) };
}
