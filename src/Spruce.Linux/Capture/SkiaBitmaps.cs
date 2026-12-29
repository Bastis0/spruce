using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Spruce.Linux.Capture;

internal static class SkiaBitmaps
{
    public static Bitmap ToAvalonia(SKBitmap source)
    {
        using var bgra = new SKBitmap(new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bgra))
        using (var image = SKImage.FromBitmap(source))
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, bgra.GetPixels(),
            new PixelSize(bgra.Width, bgra.Height), new Vector(96, 96), bgra.RowBytes);
    }
}
