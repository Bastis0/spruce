using SkiaSharp;

namespace Spruce.Core.Rendering;

/// <summary>Reading a colour at a point of a bitmap, as the "#RRGGBB" text used everywhere in the editor.</summary>
public static class PixelColor
{
    /// <summary>The colour of pixel (x, y) as "#RRGGBB" (alpha ignored, premultiplication undone); null when the point lies outside the bitmap.</summary>
    public static string? HexAt(SKBitmap bitmap, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (x < 0 || y < 0 || x >= bitmap.Width || y >= bitmap.Height) return null;
        var c = bitmap.GetPixel(x, y); // GetPixel returns non-premultiplied values
        return ToHex(c.Red, c.Green, c.Blue);
    }

    public static string ToHex(byte red, byte green, byte blue) => $"#{red:X2}{green:X2}{blue:X2}";
}
