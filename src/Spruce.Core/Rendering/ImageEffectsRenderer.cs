using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering;

/// <summary>
/// Whole-image effects applied after annotations are flattened. Always returns a new RGBA8888 premul bitmap.
/// Order: resize, rotate, flip, torn edges, rounded corners, border, margin, shadow, reflection, watermark.
/// </summary>
public static class ImageEffectsRenderer
{
    const float ShadowSigma = 6f;
    const float ShadowOffset = 4f;
    const int ShadowPad = 24; // >= offset + 3 * sigma, so the blur never gets clipped
    const int TornDepth = 6;
    const int TornStep = 8;
    const int TornSeed = 1337;
    const float ReflectionFraction = 1f / 3f;
    const float ReflectionOpacity = 0.4f;
    const int WatermarkInset = 8;

    public static SKBitmap Apply(SKBitmap input, ImageEffects effects)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(effects);

        var current = Copy(input);

        // Border mapping: Simple = frame only; Shadowed = frame + drop shadow; Torn = torn edges + drop shadow (no frame).
        // The Shadow / TornEdges flags switch those parts on independently of the style.
        var torn = effects.TornEdges || effects.Border == BorderStyle.Torn;
        var shadow = effects.Shadow || effects.Border is BorderStyle.Shadowed or BorderStyle.Torn;
        var frame = effects.Border is BorderStyle.Simple or BorderStyle.Shadowed && effects.BorderWidth > 0;

        try
        {
            if (effects.ResizeWidth is > 0 and var width) current = Replace(current, Resize(current, width));
            var quarterTurns = ((int)Math.Round(effects.RotateDegrees / 90.0) % 4 + 4) % 4;
            if (quarterTurns != 0) current = Replace(current, Rotate(current, quarterTurns));
            if (effects.FlipHorizontal || effects.FlipVertical)
                current = Replace(current, Flip(current, effects.FlipHorizontal, effects.FlipVertical));
            if (torn) current = Replace(current, Mask(current, TornPath(current.Width, current.Height)));
            if (effects.CornerRadius > 0) current = Replace(current, Mask(current, RoundedPath(current.Width, current.Height, effects.CornerRadius)));
            if (frame) current = Replace(current, Frame(current, effects.BorderWidth, BorderColor(effects.BorderColor), effects.CornerRadius));
            if (effects.Margin > 0) current = Replace(current, AddMargin(current, effects.Margin, MarginColor(effects.MarginColor)));
            if (shadow) current = Replace(current, DropShadow(current));
            if (effects.Reflection) current = Replace(current, Reflect(current));
            if (effects.Watermark is { Text.Length: > 0 } wm) DrawWatermark(current, wm);
            return current;
        }
        catch
        {
            current.Dispose(); // an effect threw mid-chain: don't leak the intermediate bitmap
            throw;
        }
    }

    static void Draw(SKCanvas canvas, SKBitmap bmp, float x, float y, SKPaint? paint = null)
    {
        using var image = SKImage.FromBitmap(bmp);
        canvas.DrawImage(image, x, y, new SKSamplingOptions(), paint);
    }

    static SKBitmap Replace(SKBitmap old, SKBitmap next)
    {
        old.Dispose();
        return next;
    }

    static SKImageInfo Info(int w, int h) => new(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);

    static SKBitmap Copy(SKBitmap src)
    {
        var bmp = new SKBitmap(Info(src.Width, src.Height));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        Draw(canvas, src, 0, 0);
        return bmp;
    }

    static SKColor BorderColor(string? value) => string.IsNullOrWhiteSpace(value) ? new SKColor(0xD8, 0xDC, 0xD9) : ColorParser.Parse(value);

    static SKColor MarginColor(string? value) => string.IsNullOrWhiteSpace(value) ? SKColors.White : ColorParser.Parse(value);

    static SKBitmap Resize(SKBitmap src, int width)
    {
        var height = Math.Max(1, (int)Math.Round(src.Height * (double)width / src.Width));
        var bmp = new SKBitmap(Info(width, height));
        using var image = SKImage.FromBitmap(src);
        using var canvas = new SKCanvas(bmp);
        using var paint = new SKPaint { IsAntialias = true };
        canvas.DrawImage(image, new SKRect(0, 0, src.Width, src.Height), new SKRect(0, 0, width, height),
            new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        return bmp;
    }

    static SKBitmap Rotate(SKBitmap src, int quarterTurns)
    {
        var swap = quarterTurns % 2 == 1;
        var bmp = new SKBitmap(Info(swap ? src.Height : src.Width, swap ? src.Width : src.Height));
        using var canvas = new SKCanvas(bmp);
        canvas.Translate(bmp.Width / 2f, bmp.Height / 2f);
        canvas.RotateDegrees(quarterTurns * 90f);
        canvas.Translate(-src.Width / 2f, -src.Height / 2f);
        Draw(canvas, src, 0, 0);
        return bmp;
    }

    static SKBitmap Flip(SKBitmap src, bool horizontal, bool vertical)
    {
        var bmp = new SKBitmap(Info(src.Width, src.Height));
        using var canvas = new SKCanvas(bmp);
        canvas.Translate(horizontal ? src.Width : 0, vertical ? src.Height : 0);
        canvas.Scale(horizontal ? -1 : 1, vertical ? -1 : 1);
        Draw(canvas, src, 0, 0);
        return bmp;
    }

    /// <summary>Keeps only the pixels inside the path (anti-aliased); the rest becomes transparent.</summary>
    static SKBitmap Mask(SKBitmap src, SKPath path)
    {
        using (path)
        {
            var bmp = new SKBitmap(Info(src.Width, src.Height));
            using var canvas = new SKCanvas(bmp);
            canvas.ClipPath(path, SKClipOperation.Intersect, true);
            Draw(canvas, src, 0, 0);
            return bmp;
        }
    }

    static float ClampRadius(int w, int h, int radius) => Math.Min(radius, Math.Min(w, h) / 2f);

    static SKPath RoundedPath(int w, int h, int radius)
    {
        var r = ClampRadius(w, h, radius);
        using var builder = new SKPathBuilder();
        builder.AddRoundRect(new SKRoundRect(new SKRect(0, 0, w, h), r, r));
        return builder.Detach();
    }

    /// <summary>Jagged outline with a fixed seed, so results are reproducible.</summary>
    static SKPath TornPath(int w, int h)
    {
        var depth = Math.Max(1, Math.Min(TornDepth, Math.Min(w, h) / 8));
        var rng = new Random(TornSeed);
        float Jitter() => rng.Next(0, depth + 1);

        using var path = new SKPathBuilder();
        path.MoveTo(Jitter(), Jitter());
        for (var x = TornStep; x < w - TornStep; x += TornStep) path.LineTo(x, Jitter());
        path.LineTo(w - Jitter(), Jitter());
        for (var y = TornStep; y < h - TornStep; y += TornStep) path.LineTo(w - Jitter(), y);
        path.LineTo(w - Jitter(), h - Jitter());
        for (var x = w - TornStep; x > TornStep; x -= TornStep) path.LineTo(x, h - Jitter());
        path.LineTo(Jitter(), h - Jitter());
        for (var y = h - TornStep; y > TornStep; y -= TornStep) path.LineTo(Jitter(), y);
        path.Close();
        return path.Detach();
    }

    static SKBitmap Frame(SKBitmap src, int width, SKColor color, int cornerRadius)
    {
        var bmp = new SKBitmap(Info(src.Width + 2 * width, src.Height + 2 * width));
        using var canvas = new SKCanvas(bmp);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        var outer = cornerRadius > 0 ? ClampRadius(src.Width, src.Height, cornerRadius) + width : 0;
        canvas.DrawRoundRect(new SKRect(0, 0, bmp.Width, bmp.Height), outer, outer, paint);
        Draw(canvas, src, width, width);
        return bmp;
    }

    static SKBitmap AddMargin(SKBitmap src, int margin, SKColor color)
    {
        var bmp = new SKBitmap(Info(src.Width + 2 * margin, src.Height + 2 * margin));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(color);
        Draw(canvas, src, margin, margin);
        return bmp;
    }

    static SKBitmap DropShadow(SKBitmap src)
    {
        var bmp = new SKBitmap(Info(src.Width + 2 * ShadowPad, src.Height + 2 * ShadowPad));
        using var canvas = new SKCanvas(bmp);
        using var filter = SKImageFilter.CreateDropShadow(ShadowOffset, ShadowOffset, ShadowSigma, ShadowSigma, new SKColor(0, 0, 0, 110));
        using var paint = new SKPaint { ImageFilter = filter };
        Draw(canvas, src, ShadowPad, ShadowPad, paint);
        return bmp;
    }

    /// <summary>Appends a vertically mirrored, fading copy below the image.</summary>
    static SKBitmap Reflect(SKBitmap src)
    {
        var reflectionHeight = Math.Max(1, (int)(src.Height * ReflectionFraction));
        var bmp = new SKBitmap(Info(src.Width, src.Height + reflectionHeight));
        using var canvas = new SKCanvas(bmp);
        Draw(canvas, src, 0, 0);

        var area = new SKRect(0, src.Height, src.Width, src.Height + reflectionHeight);
        canvas.SaveLayer(area, null);
        canvas.Translate(0, src.Height * 2f);
        canvas.Scale(1, -1);
        Draw(canvas, src, 0, 0);
        canvas.ResetMatrix();
        using var fade = new SKPaint { BlendMode = SKBlendMode.DstIn };
        fade.Shader = SKShader.CreateLinearGradient(
            new SKPoint(0, area.Top), new SKPoint(0, area.Bottom),
            new[] { new SKColor(0, 0, 0, (byte)(255 * ReflectionOpacity)), SKColors.Transparent },
            SKShaderTileMode.Clamp);
        canvas.DrawRect(area, fade);
        canvas.Restore();
        return bmp;
    }

    static void DrawWatermark(SKBitmap bmp, WatermarkSettings wm)
    {
        using var canvas = new SKCanvas(bmp);
        using var font = new SKFont(SKTypeface.Default, Math.Max(wm.FontSize, 1)) { Subpixel = true };
        var color = ColorParser.Parse(wm.Color);
        using var paint = new SKPaint
        {
            Color = color.WithAlpha((byte)Math.Clamp(Math.Round(wm.Opacity * 255), 0, 255)),
            IsAntialias = true
        };
        font.MeasureText(wm.Text, out var bounds);
        var x = wm.Position switch
        {
            WatermarkPosition.TopLeft or WatermarkPosition.BottomLeft => WatermarkInset - bounds.Left,
            WatermarkPosition.TopRight or WatermarkPosition.BottomRight => bmp.Width - WatermarkInset - bounds.Right,
            _ => bmp.Width / 2f - bounds.MidX
        };
        var y = wm.Position switch
        {
            WatermarkPosition.TopLeft or WatermarkPosition.TopRight => WatermarkInset - bounds.Top,
            WatermarkPosition.BottomLeft or WatermarkPosition.BottomRight => bmp.Height - WatermarkInset - bounds.Bottom,
            _ => bmp.Height / 2f - bounds.MidY
        };
        canvas.DrawText(wm.Text, x, y, SKTextAlign.Left, font, paint);
    }
}
