using System.Collections.Concurrent;
using System.Globalization;
using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering.Painters;

/// <summary>Font lookup (family with fallback to the default font) and word wrapping shared by the text painters.</summary>
static class TextLayout
{
    const string DefaultFamily = "Segoe UI";
    static readonly ConcurrentDictionary<string, SKTypeface> Typefaces = new(StringComparer.OrdinalIgnoreCase);

    internal static void Substitute(string family, SKTypeface typeface) => Typefaces[family] = typeface;

    internal static SKTypeface Resolve(string family) => Typefaces.GetOrAdd(family, n => SKTypeface.FromFamilyName(n) ?? SKTypeface.Default);

    public static SKFont CreateFont(string? family, double size)
    {
        var name = string.IsNullOrWhiteSpace(family) ? DefaultFamily : family;
        return new SKFont(Resolve(name), (float)Math.Max(size, 1)) { Subpixel = true };
    }

    /// <summary>Splits on explicit newlines, then wraps on word boundaries at <paramref name="maxWidth"/>; overlong words break by character.</summary>
    public static List<string> Wrap(string text, SKFont font, float maxWidth)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            var current = "";
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = current.Length == 0 ? word : current + " " + word;
                if (current.Length > 0 && font.MeasureText(candidate) > maxWidth)
                {
                    lines.Add(current);
                    candidate = word;
                }
                current = BreakLong(candidate, font, maxWidth, lines);
            }
            lines.Add(current);
        }
        return lines;
    }

    /// <summary>Emits full-width pieces of an overlong string into <paramref name="lines"/> and returns the remainder.</summary>
    static string BreakLong(string s, SKFont font, float maxWidth, List<string> lines)
    {
        while (s.Length > 1 && font.MeasureText(s) > maxWidth)
        {
            var n = s.Length - 1;
            while (n > 1 && font.MeasureText(s[..n]) > maxWidth) n--;
            lines.Add(s[..n]);
            s = s[n..];
        }
        return s;
    }

    /// <summary>Draws wrapped text top-left aligned inside <paramref name="area"/>.</summary>
    public static void DrawWrapped(SKCanvas canvas, string text, SKFont font, SKColor color, SKRect area)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = color };
        var lines = Wrap(text, font, Math.Max(area.Width, 1));
        var y = area.Top - font.Metrics.Ascent;
        foreach (var line in lines)
        {
            if (line.Length > 0) canvas.DrawText(line, area.Left, y, SKTextAlign.Left, font, paint);
            y += font.Spacing;
        }
    }
}

public sealed class TextPainter : FramedPainter<TextObject>
{
    const float Padding = 4;

    protected override SKPoint Center(TextObject o) { var r = ObjectFrame.ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, TextObject o, RenderContext ctx)
    {
        var rect = ObjectFrame.ToSk(o.Bounds);
        if (o.Background is not null)
        {
            using var fill = ShapePaints.Fill(o.Background);
            canvas.DrawRect(rect, fill);
        }
        if (o.BorderColor is not null && o.Width > 0)
        {
            using var border = ShapePaints.Stroke(o);
            border.Color = ColorParser.Parse(o.BorderColor);
            canvas.DrawRect(rect, border);
        }
        using var font = TextLayout.CreateFont(o.FontFamily, o.FontSize);
        var area = new SKRect(rect.Left + Padding, rect.Top + Padding, rect.Right - Padding, rect.Bottom - Padding);
        TextLayout.DrawWrapped(canvas, o.Text, font, ColorParser.Parse(o.Color), area);
    }
}

public sealed class CalloutPainter : FramedPainter<CalloutObject>
{
    const float Padding = 10;
    const float CornerRadius = 8;
    const float TailHalfBase = 12;

    protected override SKPoint Center(CalloutObject o) { var r = ObjectFrame.ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, CalloutObject o, RenderContext ctx)
    {
        var rect = ObjectFrame.ToSk(o.Bounds);
        using var outline = BuildOutline(rect, new SKPoint((float)o.Tail.X, (float)o.Tail.Y));
        using (var fill = ShapePaints.Fill(o.Fill))
            canvas.DrawPath(outline, fill);
        if (o.Width > 0)
        {
            using var stroke = ShapePaints.Stroke(o);
            canvas.DrawPath(outline, stroke);
        }
        using var font = TextLayout.CreateFont(null, o.FontSize);
        var area = new SKRect(rect.Left + Padding, rect.Top + Padding, rect.Right - Padding, rect.Bottom - Padding);
        TextLayout.DrawWrapped(canvas, o.Text, font, ColorParser.Parse(o.Color), area);
    }

    /// <summary>Rounded rectangle and tail triangle united into one path, so no outline runs through the bubble.</summary>
    static SKPath BuildOutline(SKRect rect, SKPoint tail)
    {
        using var body = new SKPathBuilder();
        body.AddRoundRect(rect, CornerRadius, CornerRadius);
        var bodyPath = body.Detach();
        if (rect.Contains(tail.X, tail.Y)) return bodyPath;

        // The tail grows out of the edge the tail point lies beyond most (relative to the box size).
        var dx = (tail.X - rect.MidX) / Math.Max(rect.Width / 2, 1);
        var dy = (tail.Y - rect.MidY) / Math.Max(rect.Height / 2, 1);
        var half = Math.Min(TailHalfBase, Math.Max(rect.Width, rect.Height) / 4);
        using var tri = new SKPathBuilder();
        if (Math.Abs(dy) >= Math.Abs(dx))
        {
            var cx = Clamp(tail.X, rect.Left + CornerRadius + half, rect.Right - CornerRadius - half, rect.MidX);
            var edge = dy < 0 ? rect.Top : rect.Bottom;
            var inset = dy < 0 ? 1 : -1; // reach 1px into the body so the union has no seam
            tri.MoveTo(cx - half, edge + inset);
            tri.LineTo(tail);
            tri.LineTo(cx + half, edge + inset);
        }
        else
        {
            var cy = Clamp(tail.Y, rect.Top + CornerRadius + half, rect.Bottom - CornerRadius - half, rect.MidY);
            var edge = dx < 0 ? rect.Left : rect.Right;
            var inset = dx < 0 ? 1 : -1;
            tri.MoveTo(edge + inset, cy - half);
            tri.LineTo(tail);
            tri.LineTo(edge + inset, cy + half);
        }
        tri.Close();
        using var triPath = tri.Detach();
        var united = bodyPath.Op(triPath, SKPathOp.Union);
        bodyPath.Dispose();
        return united ?? throw new InvalidOperationException("Could not unite the callout body and tail.");
    }

    static float Clamp(float v, float min, float max, float fallback) => min > max ? fallback : Math.Clamp(v, min, max);
}

public sealed class StepPainter : FramedPainter<StepObject>
{
    protected override SKPoint Center(StepObject o) => new((float)o.At.X, (float)o.At.Y);

    protected override void Draw(SKCanvas canvas, StepObject o, RenderContext ctx)
    {
        var center = Center(o);
        var radius = (float)Math.Max(o.Size, 1) / 2;
        using (var fill = ShapePaints.Fill(o.Fill))
            canvas.DrawCircle(center, radius, fill);

        var label = ctx.StepNumbers[o.Id].ToString(CultureInfo.InvariantCulture);
        using var font = TextLayout.CreateFont(null, o.Size * 0.55);
        font.Embolden = true;
        font.MeasureText(label, out var bounds);
        using var paint = new SKPaint { IsAntialias = true, Color = ColorParser.Parse(o.TextColor) };
        // Centered on the measured glyph bounds, both horizontally and vertically.
        canvas.DrawText(label, center.X - bounds.MidX, center.Y - bounds.MidY, SKTextAlign.Left, font, paint);
    }
}

/// <summary>Marker pen: multiplies the object color (with its opacity) onto what is below, so the underground shows through.</summary>
public sealed class HighlightPainter : FramedPainter<HighlightObject>
{
    protected override bool UsesLayer => false;

    protected override SKPoint Center(HighlightObject o) { var r = ObjectFrame.ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, HighlightObject o, RenderContext ctx)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            BlendMode = SKBlendMode.Multiply,
            Color = ColorParser.Parse(o.Color).WithAlpha((byte)Math.Round(Math.Clamp(o.Opacity, 0, 1) * 255)),
        };
        canvas.DrawRect(ObjectFrame.ToSk(o.Bounds), paint);
    }
}
