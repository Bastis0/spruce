using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace Spruce.App.Imaging;

/// <summary>Conversions between SkiaSharp bitmaps and WPF bitmap types (SkiaSharp.Views.WPF is not used).</summary>
public static class BitmapInterop
{
    /// <summary>Frozen, 96 DPI copy of <paramref name="bitmap"/>; pixels map 1:1.</summary>
    public static BitmapSource ToBitmapSource(SKBitmap bitmap)
    {
        SKBitmap? converted = null;
        try
        {
            var source = bitmap;
            if (bitmap.ColorType != SKColorType.Bgra8888)
            {
                converted = bitmap.Copy(SKColorType.Bgra8888);
                source = converted;
            }

            var format = source.AlphaType switch
            {
                SKAlphaType.Opaque => PixelFormats.Bgr32,
                SKAlphaType.Unpremul => PixelFormats.Bgra32,
                _ => PixelFormats.Pbgra32,
            };
            var result = BitmapSource.Create(source.Width, source.Height, 96, 96, format, null, source.GetPixels(), source.ByteCount, source.RowBytes);
            result.Freeze();
            return result;
        }
        finally
        {
            converted?.Dispose();
        }
    }

    /// <summary>Empty premultiplied-BGRA bitmap at 96 DPI, the format Skia surfaces on its back buffer use.</summary>
    public static WriteableBitmap CreateWriteable(int width, int height)
        => new(width, height, 96, 96, PixelFormats.Pbgra32, null);

    /// <summary>Skia surface drawing straight into the locked back buffer; call between <c>Lock()</c> and <c>Unlock()</c>.</summary>
    public static SKSurface CreateSurface(WriteableBitmap target)
    {
        var info = new SKImageInfo(target.PixelWidth, target.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        return SKSurface.Create(info, target.BackBuffer, target.BackBufferStride)
            ?? throw new InvalidOperationException("Zeichenfläche konnte nicht erstellt werden.");
    }
}
