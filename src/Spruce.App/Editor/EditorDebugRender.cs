#if DEBUG
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Rect = System.Windows.Rect;

namespace Spruce.App.Editor;

/// <summary>
/// Developer check (`--debug-render-editor out.png`): builds a throw-away workspace with one synthetic capture and a
/// sidecar holding one object of every kind, lays the editor window out without ever showing it (arrow tool active,
/// nothing selected), and renders it to a PNG. With <c>--debug-render-editor-effects</c> the effects panel is open, showing a
/// shadowed border, rounded corners, a margin and a watermark; with <c>--debug-render-editor-step</c> the selection tool is
/// active and the third step is selected (enlarged, continuing with 5: grips, "Nummer" and "Weiter mit"); with <c>--debug-render-editor-text</c> the text box is selected
/// (property bar with "Rahmen"); with <c>--debug-render-editor-grid out.png [width]</c> the grid is shown (spacing 20, 30 %) with a
/// horizontal arrow, and the drop-down is written next to it as <c>out-popup.png</c>. An optional scale (<c>--debug-render-editor out.png 1.5</c>)
/// emulates a monitor at 150 %: the PNG then has 1.5 times the pixels. Not part of release builds.
/// </summary>
internal static class EditorDebugRender
{
    private const int DefaultWidth = 1100;
    private const int Height = 720;

    public enum Variant { Plain, Effects, StepSelected, TextSelected, Grid }

    public static async void Start(string outputPath, Variant variant, double scale = 1, int width = DefaultWidth)
    {
        try
        {
            await RunAsync(outputPath, variant, scale, width);
            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            AppLog.Error("--debug-render-editor fehlgeschlagen", ex);
            Application.Current.Shutdown(1);
        }
    }

    private static async Task RunAsync(string outputPath, Variant variant, double scale, int width)
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
            string id;
            using (var capture = DrawCapture()) id = store.Add(capture, DateTimeOffset.Now);
            store.GetOrCreateSidecar(id); // creates .src.png and an empty sidecar
            var document = BuildDocument(withHorizontalArrow: variant == Variant.Grid);
            if (variant == Variant.StepSelected && document.Objects.Find(o => o.Id == "s3") is StepObject jump)
            {
                jump.ContinueAt = 5; // 1, 2, 5 with the last one enlarged: shows "Weiter mit" and the grips
                jump.Size = 44;
            }
            File.WriteAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), AnnotationJson.Serialize(document));

            var window = EditorWindow.Create(layout, new AppSettings(), () => { }, WorkspaceRegistry.DefaultWorkspace, id);
            window.Surface.ApplyDpi(scale); // an unshown window never learns its monitor
            if (variant is Variant.StepSelected or Variant.TextSelected)
            {
                window.ViewModel.ActivateSelectTool();
                window.ViewModel.Select([variant == Variant.StepSelected ? "s3" : "text"]);
            }
            else
            {
                // arrow tool active, nothing selected: the property bar shows the arrow defaults
                window.ViewModel.ActiveTool = System.Linq.Enumerable.First(window.ViewModel.Tools, t => t.Id == "arrow");
            }

            if (variant == Variant.Effects) await ShowEffectsAsync(window.ViewModel);
            if (variant == Variant.Grid)
            {
                // grid shown, spacing 20 and visibility 30 % (the defaults of those two); the settings object is a throw-away
                window.ViewModel.Grid.Visible = true;
                window.ViewModel.Grid.Spacing = 20;
                window.ViewModel.Grid.OpacityPercent = 30;
            }

            var size = new Size(width, Height);
            // An unshown Window has no HWND and does not lay out its template, so its content is rendered directly.
            var content = (FrameworkElement)window.Content;
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.Background);
            window.Surface.FlushRender();
            content.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ContextIdle);
            window.Surface.FlushRender();
            content.UpdateLayout();

            var background = new DrawingVisual();
            using (var dc = background.RenderOpen()) dc.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(size));
            var bitmap = new RenderTargetBitmap((int)Math.Round(width * scale), (int)Math.Round(Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(background);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            await using (var file = File.Create(outputPath)) encoder.Save(file);
            if (variant == Variant.Grid) await RenderGridPanelAsync(window, Path.ChangeExtension(outputPath, null) + "-popup.png", scale);
            AppLog.Write($"[debug-render-editor] gerendert nach {outputPath}, Zoom {window.ViewModel.Zoom:0.00}, Skalierung {scale:0.00}");
            window.ViewModel.Dispose();
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>The grid drop-down (a popup cannot show in an unshown window), rendered on its own on the window's background.</summary>
    private static async Task RenderGridPanelAsync(EditorWindow window, string outputPath, double scale)
    {
        var panel = new GridOptionsPanel { DataContext = window.ViewModel.Grid, Margin = new Thickness(12) };
        var size = new Size(300, 176);
        panel.Measure(size);
        panel.Arrange(new Rect(size));
        panel.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.Background);
        panel.UpdateLayout();

        var background = new DrawingVisual();
        using (var dc = background.RenderOpen()) dc.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(size));
        var bitmap = new RenderTargetBitmap((int)Math.Round(size.Width * scale), (int)Math.Round(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(background);
        bitmap.Render(panel);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        await using var file = File.Create(outputPath);
        encoder.Save(file);
    }

    /// <summary>Opens the effects panel with a visible set of effects and waits for its preview.</summary>
    private static async Task ShowEffectsAsync(EditorViewModel viewModel)
    {
        var panel = viewModel.EffectsPanel;
        panel.BorderStyle = BorderStyle.Shadowed;
        panel.BorderColor = "#1F5C3A";
        panel.CornerRadius = 12;
        panel.Margin = 16;
        panel.WatermarkText = "Entwurf";
        panel.WatermarkColor = "#1C1F1D";
        panel.WatermarkOpacity = 70;
        panel.IsOpen = true;
        await panel.PreviewIdle;
    }

    /// <summary>One of each object type, laid out so nothing hides anything else.</summary>
    private static AnnotationDocument BuildDocument(bool withHorizontalArrow = false)
    {
        var rect = new RectObject { Id = "rect", Bounds = new Spruce.Core.Geometry.Rect(330, 120, 200, 90), Width = 4 };

        var freehand = new FreehandObject { Id = "free", Width = 4, Color = "#D93025" };
        for (var i = 0; i <= 16; i++) freehand.Points.Add(new Spruce.Core.Geometry.Point(40 + i * 9, 62 + Math.Sin(i * 0.9) * 14));

        var polygon = new FreehandObject { Id = "polygon", Width = 3, Closed = true, Color = "#1A73E8" };
        foreach (var (x, y) in new[] { (190.0, 100.0), (290.0, 130.0), (265.0, 215.0), (200.0, 195.0), (160.0, 150.0) })
            polygon.Points.Add(new Spruce.Core.Geometry.Point(x, y));

        var doc = new AnnotationDocument { Source = "x.src.png" };
        doc.Objects.AddRange(
        [
            new ArrowObject { Id = "arrow", From = new Spruce.Core.Geometry.Point(150, 400), To = new Spruce.Core.Geometry.Point(300, 270), Width = 5 },
            new LineObject { Id = "line", From = new Spruce.Core.Geometry.Point(40, 470), To = new Spruce.Core.Geometry.Point(240, 470), Width = 3, Dash = Spruce.Core.Annotations.DashStyle.Dashed, Color = "#1A73E8" },
            rect,
            new EllipseObject { Id = "ellipse", Bounds = new Spruce.Core.Geometry.Rect(560, 125, 150, 85), Width = 4, Color = "#F9AB00" },
            freehand,
            polygon,
            new StepObject { Id = "s1", At = new Spruce.Core.Geometry.Point(70, 150) },
            new StepObject { Id = "s2", At = new Spruce.Core.Geometry.Point(70, 215) },
            new StepObject { Id = "s3", At = new Spruce.Core.Geometry.Point(70, 280) },
            new TextObject { Id = "text", Bounds = new Spruce.Core.Geometry.Rect(330, 240, 190, 40), Text = "Hier klicken", FontSize = 20, Color = "#1C1F1D", Background = "#FFFFFF", BorderColor = "#1C1F1D" },
            new CalloutObject { Id = "callout", Bounds = new Spruce.Core.Geometry.Rect(560, 250, 190, 70), Text = "Wichtig!", Tail = new Spruce.Core.Geometry.Point(535, 385), Width = 3 },
            new HighlightObject { Id = "highlight", Bounds = new Spruce.Core.Geometry.Rect(330, 330, 200, 28), Color = "#F9AB00" },
            new ObfuscateObject { Id = "pixel", Bounds = new Spruce.Core.Geometry.Rect(560, 395, 150, 36), Mode = ObfuscateMode.Pixelate },
            new RedactObject { Id = "redact", Bounds = new Spruce.Core.Geometry.Rect(560, 445, 150, 28) },
            new MagnifierObject { Id = "magnifier", SourceBounds = new Spruce.Core.Geometry.Rect(215, 50, 80, 50), TargetBounds = new Spruce.Core.Geometry.Rect(580, 20, 180, 90), Zoom = 2 },
        ]);
        if (withHorizontalArrow) doc.Objects.Add(new ArrowObject { Id = "arrow-h", From = new Spruce.Core.Geometry.Point(300, 420), To = new Spruce.Core.Geometry.Point(520, 420), Width = 4 });
        return doc;
    }

    /// <summary>800 x 500 stand-in for a screenshot: a window with title bar, side menu and a few lines of "text".</summary>
    private static SKBitmap DrawCapture()
    {
        var bitmap = new SKBitmap(800, 500);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(0xF3, 0xF4, 0xF6));
        using var paint = new SKPaint { IsAntialias = true };

        paint.Color = new SKColor(0x2B, 0x57, 0x8C);
        canvas.DrawRect(0, 0, 800, 28, paint);
        paint.Color = new SKColor(0xE4, 0xE7, 0xEC);
        canvas.DrawRect(0, 28, 150, 472, paint);
        paint.Color = new SKColor(0xC9, 0xCF, 0xD8);
        for (var i = 0; i < 6; i++) canvas.DrawRoundRect(14, 50 + i * 40, 120, 22, 4, 4, paint);

        paint.Color = new SKColor(0xB9, 0xC0, 0xCB);
        for (var row = 0; row < 12; row++) canvas.DrawRoundRect(170, 48 + row * 38, 150 + (row * 53) % 260, 12, 3, 3, paint);
        paint.Color = new SKColor(0xFF, 0xFF, 0xFF);
        canvas.DrawRoundRect(330, 120, 200, 90, 6, 6, paint);
        canvas.DrawRoundRect(560, 125, 150, 85, 6, 6, paint);
        paint.Color = new SKColor(0xDA, 0xE0, 0xE8);
        canvas.DrawRoundRect(330, 330, 200, 28, 4, 4, paint);

        using var font = new SKFont(SKTypeface.Default, 14);
        using var text = new SKPaint { Color = new SKColor(0x1C, 0x1F, 0x1D), IsAntialias = true };
        canvas.DrawText("Einstellungen", 10, 20, SKTextAlign.Left, font, new SKPaint { Color = SKColors.White, IsAntialias = true });
        canvas.DrawText("Benutzer: m.mustermann", 565, 415, SKTextAlign.Left, font, text);
        canvas.DrawText("Passwort: geheim123", 565, 462, SKTextAlign.Left, font, text);
        canvas.DrawText("Speichern", 340, 350, SKTextAlign.Left, font, text);
        return bitmap;
    }
}
#endif
