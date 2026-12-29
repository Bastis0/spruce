using System;
using SkiaSharp;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Capture;

/// <summary>Draws the overlay's 8x magnifier panel (pixel zoom, crosshair, "x:… y:… · B×H" label) onto a Skia canvas.</summary>
internal sealed class MagnifierView : IDisposable
{
    public const int Zoom = 8;
    public const int SourceSize = 21; // odd, so the pixel under the pointer is the centre cell
    private const int ImageSize = SourceSize * Zoom;
    private const int Padding = 8;
    private const int LabelGap = 6;
    private const int LabelHeight = 16;

    private readonly SKTypeface typeface;
    private readonly SKFont font;
    private readonly SKColor accent;

    public MagnifierView(SKColor accent)
    {
        this.accent = accent;
        typeface = SKTypeface.FromFamilyName("Noto Sans") ?? SKTypeface.Default;
        font = new SKFont(typeface, 12) { Subpixel = true };
    }

    /// <summary>Panel size in pixels for the given label.</summary>
    public (int Width, int Height) Measure(string label)
    {
        int textWidth = (int)Math.Ceiling(font.MeasureText(label));
        return (Math.Max(ImageSize + 2 * Padding, textWidth + 2 * Padding), Padding + ImageSize + LabelGap + LabelHeight + Padding);
    }

    /// <param name="cursorBitmap">Pointer position in bitmap pixels (centre of the magnified area).</param>
    /// <param name="box">Panel rectangle in bitmap pixels, from <see cref="Measure"/>.</param>
    public void Draw(SKCanvas canvas, SKImage shot, PixelPoint cursorBitmap, PixelRect box, string label)
    {
        var panel = SKRect.Create(box.X, box.Y, box.W, box.H);
        using (var fill = new SKPaint { Color = new SKColor(0x1C, 0x1F, 0x1D, 0xEE), IsAntialias = true })
            canvas.DrawRoundRect(panel, 6, 6, fill);
        using (var border = new SKPaint { Color = accent.WithAlpha(0xFF), IsAntialias = true, IsStroke = true, StrokeWidth = 1 })
            canvas.DrawRoundRect(SKRect.Create(box.X + 0.5f, box.Y + 0.5f, box.W - 1, box.H - 1), 6, 6, border);

        int areaX = box.X + (box.W - ImageSize) / 2, areaY = box.Y + Padding;
        var area = SKRect.Create(areaX, areaY, ImageSize, ImageSize);

        canvas.Save();
        canvas.ClipRect(area);
        using (var black = new SKPaint { Color = SKColors.Black })
            canvas.DrawRect(area, black);

        // Source window around the pointer, cut down to the bitmap; the destination shrinks with it.
        int half = SourceSize / 2;
        int sx0 = cursorBitmap.X - half, sy0 = cursorBitmap.Y - half;
        int cx0 = Math.Max(sx0, 0), cy0 = Math.Max(sy0, 0);
        int cx1 = Math.Min(sx0 + SourceSize, shot.Width), cy1 = Math.Min(sy0 + SourceSize, shot.Height);
        if (cx1 > cx0 && cy1 > cy0)
        {
            var src = SKRect.Create(cx0, cy0, cx1 - cx0, cy1 - cy0);
            var dst = SKRect.Create(areaX + (cx0 - sx0) * Zoom, areaY + (cy0 - sy0) * Zoom, (cx1 - cx0) * Zoom, (cy1 - cy0) * Zoom);
            canvas.DrawImage(shot, src, dst, new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None), null);
        }

        DrawCrosshair(canvas, areaX, areaY);
        canvas.Restore();

        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(label, box.X + box.W / 2f, areaY + ImageSize + LabelGap + 12, SKTextAlign.Center, font, text);
    }

    private static void DrawCrosshair(SKCanvas canvas, int areaX, int areaY)
    {
        float cell = areaX + (SourceSize / 2) * Zoom;
        float cellY = areaY + (SourceSize / 2) * Zoom;
        float centreX = cell + Zoom / 2f, centreY = cellY + Zoom / 2f;

        using var line = new SKPaint { Color = new SKColor(255, 255, 255, 150), StrokeWidth = 1, IsStroke = true };
        canvas.DrawLine(areaX, centreY, cell - 1, centreY, line);
        canvas.DrawLine(cell + Zoom + 1, centreY, areaX + ImageSize, centreY, line);
        canvas.DrawLine(centreX, areaY, centreX, cellY - 1, line);
        canvas.DrawLine(centreX, cellY + Zoom + 1, centreX, areaY + ImageSize, line);

        using var outer = new SKPaint { Color = SKColors.Black, StrokeWidth = 1, IsStroke = true };
        using var inner = new SKPaint { Color = SKColors.White, StrokeWidth = 1, IsStroke = true };
        canvas.DrawRect(SKRect.Create(cell - 0.5f, cellY - 0.5f, Zoom + 1, Zoom + 1), outer);
        canvas.DrawRect(SKRect.Create(cell + 0.5f, cellY + 0.5f, Zoom - 1, Zoom - 1), inner);
    }

    public void Dispose()
    {
        font.Dispose();
        typeface.Dispose();
    }
}
