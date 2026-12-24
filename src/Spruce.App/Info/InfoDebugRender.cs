#if DEBUG
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Spruce.App.Info;

/// <summary>Developer check (`--debug-render-info out.png`): lays the info window out hidden and renders it. Never shows it.</summary>
internal static class InfoDebugRender
{
    public static async Task RunAsync(string outputPath)
    {
        var window = new InfoWindow();
        // An unshown Window does not lay out its template, so its content is rendered directly.
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(window.Width, double.PositiveInfinity));
        var size = new Size(window.Width, System.Math.Ceiling(content.DesiredSize.Height));
        content.Arrange(new Rect(size));
        content.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);

        var background = new DrawingVisual();
        using (var dc = background.RenderOpen()) dc.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(size));
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(background);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        await using var stream = File.Create(outputPath);
        encoder.Save(stream);
    }
}
#endif
