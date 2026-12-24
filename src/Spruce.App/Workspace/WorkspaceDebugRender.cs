#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Workspace;

/// <summary>
/// Developer check (`--debug-render-workspace out.png`): builds a throw-away workspace with synthetic captures,
/// lays the window out without ever showing it, and renders it to a PNG. Not part of release builds.
/// </summary>
internal static class WorkspaceDebugRender
{
    public static async Task RunAsync(string outputPath)
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
            CreateCaptures(layout, store);

            var settings = new AppSettings();
            var viewModel = new WorkspaceViewModel(layout, settings, () => { }, WorkspaceRegistry.DefaultWorkspace);
            var window = new WorkspaceWindow(viewModel, null) { Width = 900, Height = 600 };

            await viewModel.RefreshAsync();
            // select two tiles so the selection look is part of the picture
            foreach (var item in viewModel.Items.Skip(1).Take(2)) item.IsSelected = true;
            await viewModel.LoadAllThumbnailsAsync();
            await Dispatcher.Yield(DispatcherPriority.Background);

            var size = new Size(900, 600);
            // An unshown Window has no HWND and does not lay out its template, so its content is rendered directly.
            var content = (FrameworkElement)window.Content;
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ContextIdle);
            content.UpdateLayout();

            var background = new DrawingVisual();
            using (var dc = background.RenderOpen()) dc.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(size));
            var bitmap = new RenderTargetBitmap(900, 600, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(background);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            await using var file = File.Create(outputPath);
            encoder.Save(file);
            AppLog.Write($"[debug-render-workspace] {viewModel.Items.Count} Aufnahmen gerendert nach {outputPath}");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void CreateCaptures(PathLayout layout, WorkspaceStore store)
    {
        var today = DateTime.Today;
        (DateTime When, string Label, SKColor Color, int W, int H)[] plan =
        [
            (today.AddHours(14).AddMinutes(22).AddSeconds(31), "Heute 1", new SKColor(0x2E, 0x7D, 0x52), 1280, 800),
            (today.AddHours(14).AddMinutes(19).AddSeconds(2), "Heute 2", new SKColor(0x3B, 0x6E, 0xA5), 1280, 800),
            (today.AddHours(13).AddMinutes(58).AddSeconds(44), "Heute 3", new SKColor(0xC9, 0x8A, 0x2B), 600, 900),
            (today.AddHours(13).AddMinutes(40).AddSeconds(18), "Heute 4", new SKColor(0x8A, 0x4F, 0x9E), 1600, 700),
            (today.AddHours(11).AddMinutes(5).AddSeconds(9), "Heute 5", new SKColor(0x5A, 0x64, 0x60), 1280, 800),
            (today.AddHours(9).AddMinutes(12).AddSeconds(51), "Heute 6", new SKColor(0x1F, 0x5C, 0x3A), 1280, 800),
            (today.AddDays(-1).AddHours(17).AddMinutes(30).AddSeconds(1), "Gestern 1", new SKColor(0xB0, 0x5A, 0x4B), 1280, 800),
            (today.AddDays(-1).AddHours(16).AddMinutes(2).AddSeconds(40), "Gestern 2", new SKColor(0x4B, 0x8F, 0xB0), 900, 900),
            (today.AddDays(-1).AddHours(10).AddMinutes(44).AddSeconds(12), "Gestern 3", new SKColor(0x6E, 0x8F, 0x3B), 1280, 800),
            (today.AddDays(-1).AddHours(8).AddMinutes(1).AddSeconds(3), "Gestern 4", new SKColor(0x7A, 0x7A, 0x9E), 1920, 1080),
            (today.AddDays(-7).AddHours(15).AddMinutes(11).AddSeconds(22), "Älter 1", new SKColor(0xA5, 0x6F, 0x3B), 1280, 800),
            (today.AddDays(-7).AddHours(15).AddMinutes(9).AddSeconds(47), "Älter 2", new SKColor(0x3B, 0xA5, 0x9B), 1280, 800),
            (today.AddDays(-7).AddHours(9).AddMinutes(30).AddSeconds(0), "Älter 3", new SKColor(0x9E, 0x3B, 0x5A), 800, 1200),
            (today.AddDays(-7).AddHours(9).AddMinutes(29).AddSeconds(15), "Älter 4", new SKColor(0x44, 0x55, 0x66), 1280, 800),
        ];

        var ids = plan.Select(p => store.Add(Draw(p.Label, p.Color, p.W, p.H), new DateTimeOffset(p.When))).ToList();
        store.GetOrCreateSidecar(ids[1]); // two captures with a sidecar = "bearbeitet"
        store.GetOrCreateSidecar(ids[6]);
    }

    private static SKBitmap Draw(string label, SKColor color, int width, int height)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        using var paint = new SKPaint { Color = SKColors.White.WithAlpha(60), IsAntialias = true };
        canvas.DrawRect(width * 0.08f, height * 0.12f, width * 0.84f, height * 0.08f, paint);
        canvas.DrawRect(width * 0.08f, height * 0.28f, width * 0.55f, height * 0.55f, paint);
        using var font = new SKFont(SKTypeface.Default, Math.Max(24, height / 8f));
        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(label, width * 0.08f, height * 0.93f, SKTextAlign.Left, font, text);
        return bitmap;
    }
}
#endif
