#if DEBUG
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Spruce.App.Tray;

/// <summary>
/// Developer check (`--debug-render-toast out.png`): lays the tray note out without showing it and renders it into the
/// bottom-right corner of a stand-in desktop with a taskbar, where it appears at run time. Not part of release builds.
/// </summary>
internal static class ToastDebugRender
{
    private const int Width = 520;
    private const int Height = 200;
    private const int TaskbarHeight = 48;

    public static void Run(string outputPath)
    {
        var toast = new ToastWindow { Text = "Aufnahme kopiert" };
        var content = (FrameworkElement)toast.Content;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = content.DesiredSize;
        var at = new Point(Width - size.Width - 12, Height - TaskbarHeight - size.Height - 12);
        content.Arrange(new Rect(at, size));
        content.UpdateLayout();

        var scene = new DrawingVisual();
        using (var dc = scene.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x9F, 0xB4, 0xC7), Color.FromRgb(0x6E, 0x86, 0x9E), 90), null, new Rect(0, 0, Width, Height));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xEE, 0xF0, 0xF2)), null, new Rect(0, Height - TaskbarHeight, Width, TaskbarHeight));
        }
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(scene);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using (var file = File.Create(outputPath)) encoder.Save(file);
        AppLog.Write($"[debug-render-toast] gerendert nach {outputPath}, Hinweis {size.Width:0}×{size.Height:0} DIPs");
        toast.Close();
    }
}
#endif
