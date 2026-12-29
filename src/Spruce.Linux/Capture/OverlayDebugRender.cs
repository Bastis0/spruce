#if DEBUG
using Avalonia;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Spruce.Core.Geometry;
using Rect = Avalonia.Rect;
using Size = Avalonia.Size;
using PixelRect = Spruce.Core.Geometry.PixelRect;
using PixelPoint = Spruce.Core.Geometry.PixelPoint;

namespace Spruce.Linux.Capture;

/// <summary><c>--debug-render-overlay out.png</c>: the overlay with a made-up picture and a held drag, never on screen.</summary>
internal static class OverlayDebugRender
{
    public static void Run(string output, bool pickColor = false)
    {
        using var sample = new SKBitmap(1920, 1280, SKColorType.Rgb888x, SKAlphaType.Opaque); // as KWin delivers it
        using (var canvas = new SKCanvas(sample))
        {
            canvas.Clear(new SKColor(0xF4, 0xF4, 0xF2));
            canvas.Scale(1.6f);
            using var paint = new SKPaint { IsAntialias = true };
            using var font = new SKFont(SKTypeface.Default, 28);
            for (var i = 0; i < 16; i++)
            {
                paint.Color = SKColors.Black;
                canvas.DrawText($"Zeile {i + 1}: Beispieltext für die Überlagerung", 40, 50 + i * 46, SKTextAlign.Left, font, paint);
                paint.Color = new SKColor((byte)(i * 15), 0x80, 0xC0);
                canvas.DrawRect(900, 20 + i * 46, 240, 36, paint);
            }
            var x = 420; // red, green, blue in this order: swapped channels would show at once
            foreach (var color in new[] { SKColors.Red, SKColors.Lime, SKColors.Blue })
            {
                paint.Color = color;
                canvas.DrawRect(x, 330, 100, 100, paint);
                x += 110;
            }
        }
        using var image = SKImage.FromBitmap(sample);
        using var view = new OverlayView(image, new PixelRect(0, 0, 1920, 1280), pickColor);
        var size = new Size(1200, 800);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.Simulate(new PixelPoint(192, 208), new PixelPoint(1152, 752));
        using var target = new RenderTargetBitmap(new Avalonia.PixelSize(1200, 800));
        target.Render(view);
        target.Save(output, new PngBitmapEncoderOptions());
    }
}
#endif
