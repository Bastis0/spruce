using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Tests;

/// <summary>Shared by all rendering tests.</summary>
public static class TestHelpers
{
    public static SKBitmap White(int w, int h)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        bmp.Erase(SKColors.White);
        return bmp;
    }

    public static SKBitmap Checkerboard(int w, int h, int cell)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                bmp.SetPixel(x, y, ((x / cell) + (y / cell)) % 2 == 0 ? SKColors.Black : SKColors.White);
        return bmp;
    }

    public static AnnotationDocument Doc(params AnnotationObject[] objects)
    {
        var doc = new AnnotationDocument();
        doc.Objects.AddRange(objects);
        return doc;
    }
}
