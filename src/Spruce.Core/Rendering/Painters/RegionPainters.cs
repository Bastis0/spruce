using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering.Painters;

/// <summary>Covers its bounds completely: ignores opacity, shadow and rotation (a see-through redaction would leak content).</summary>
public sealed class RedactPainter : FramedPainter<RedactObject>
{
    protected override bool Rotates => false;
    protected override bool UsesLayer => false;

    protected override SKPoint Center(RedactObject o) { var r = ObjectFrame.ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, RedactObject o, RenderContext ctx)
    {
        using var fill = ShapePaints.Fill(o.Fill);
        fill.IsAntialias = false;
        canvas.DrawRect(ObjectFrame.ToSk(o.Bounds), fill);
    }
}

/// <summary>Pixelates or blurs the source pixels under <see cref="ObfuscateObject.Bounds"/>. Axis-aligned: ignores rotation.</summary>
public sealed class ObfuscatePainter : FramedPainter<ObfuscateObject>
{
    protected override bool Rotates => false;

    protected override SKPoint Center(ObfuscateObject o) { var r = ObjectFrame.ToSk(o.Bounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, ObfuscateObject o, RenderContext ctx)
    {
        var region = ClampToImage(o.Bounds, ctx.Source);
        if (region.IsEmpty) return;
        if (o.Mode == ObfuscateMode.Blur) Blur(canvas, ctx.Source, region, o.Strength);
        else Pixelate(canvas, ctx.Source, region, o.Strength);
    }

    static SKRectI ClampToImage(Geometry.Rect r, SKBitmap source)
    {
        var left = Math.Max((int)Math.Floor(r.X), 0);
        var top = Math.Max((int)Math.Floor(r.Y), 0);
        var right = Math.Min((int)Math.Ceiling(r.X + r.W), source.Width);
        var bottom = Math.Min((int)Math.Ceiling(r.Y + r.H), source.Height);
        return right <= left || bottom <= top ? SKRectI.Empty : new SKRectI(left, top, right, bottom);
    }

    /// <summary>Blocks of Strength x Strength pixels (starting at the region's top-left), each filled with its average color.</summary>
    static void Pixelate(SKCanvas canvas, SKBitmap source, SKRectI region, double strength)
    {
        var block = Math.Max((int)Math.Round(strength), 1);
        using var subset = new SKBitmap();
        if (!source.ExtractSubset(subset, region)) return;
        var pixels = subset.Pixels;
        using var paint = new SKPaint { IsAntialias = false, BlendMode = SKBlendMode.Src };
        for (var by = 0; by < region.Height; by += block)
            for (var bx = 0; bx < region.Width; bx += block)
            {
                var w = Math.Min(block, region.Width - bx);
                var h = Math.Min(block, region.Height - by);
                long r = 0, g = 0, b = 0, a = 0;
                for (var y = by; y < by + h; y++)
                    for (var x = bx; x < bx + w; x++)
                    {
                        var c = pixels[y * region.Width + x];
                        r += c.Red; g += c.Green; b += c.Blue; a += c.Alpha;
                    }
                long n = (long)w * h;
                paint.Color = new SKColor((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
                canvas.DrawRect(new SKRect(region.Left + bx, region.Top + by, region.Left + bx + w, region.Top + by + h), paint);
            }
    }

    /// <summary>Blurs the whole source and shows it through a clip of the region, so edges blur with their real neighbours.</summary>
    static void Blur(SKCanvas canvas, SKBitmap source, SKRectI region, double strength)
    {
        var sigma = (float)Math.Max(strength / 2, 0.5);
        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint
        {
            BlendMode = SKBlendMode.Src,
            ImageFilter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp),
        };
        canvas.Save();
        canvas.ClipRect(SKRect.Create(region.Left, region.Top, region.Width, region.Height));
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(), paint);
        canvas.Restore();
    }
}

/// <summary>Shows <see cref="MagnifierObject.SourceBounds"/> of the source image scaled into <see cref="MagnifierObject.TargetBounds"/> with a frame. Ignores rotation.</summary>
public sealed class MagnifierPainter : FramedPainter<MagnifierObject>
{
    protected override bool Rotates => false;

    protected override SKPoint Center(MagnifierObject o) { var r = ObjectFrame.ToSk(o.TargetBounds); return new(r.MidX, r.MidY); }

    protected override void Draw(SKCanvas canvas, MagnifierObject o, RenderContext ctx)
    {
        var target = ObjectFrame.ToSk(o.TargetBounds);
        var source = ObjectFrame.ToSk(o.SourceBounds);
        if (source.Width > 0 && source.Height > 0 && target.Width > 0 && target.Height > 0)
        {
            // Clamp the source area to the image and shrink the target by the same proportion.
            var visible = SKRect.Intersect(source, new SKRect(0, 0, ctx.Source.Width, ctx.Source.Height));
            if (!visible.IsEmpty)
            {
                var sx = target.Width / source.Width;
                var sy = target.Height / source.Height;
                var dest = new SKRect(
                    target.Left + (visible.Left - source.Left) * sx, target.Top + (visible.Top - source.Top) * sy,
                    target.Left + (visible.Right - source.Left) * sx, target.Top + (visible.Bottom - source.Top) * sy);
                // Enlarging keeps hard pixels (nearest); shrinking is smoothed.
                var sampling = sx >= 1 && sy >= 1 ? new SKSamplingOptions(SKFilterMode.Nearest) : new SKSamplingOptions(SKFilterMode.Linear);
                using var image = SKImage.FromBitmap(ctx.Source);
                canvas.Save();
                canvas.ClipRect(target);
                canvas.DrawImage(image, visible, dest, sampling);
                canvas.Restore();
            }
        }
        if (o.Width > 0)
        {
            using var frame = ShapePaints.Stroke(o);
            canvas.DrawRect(target, frame);
        }
    }
}
