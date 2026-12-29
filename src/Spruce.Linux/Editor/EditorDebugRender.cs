#if DEBUG
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Editor.Tools;
using Rect = Avalonia.Rect;
using Size = Avalonia.Size;

namespace Spruce.Linux.Editor;

/// <summary>
/// <c>--debug-render-editor out.png [scale]</c>: a throw-away workspace with one synthetic capture and one object of every
/// kind, the whole editor window (select tool, the rectangle selected, grid on) without ever showing it.
/// </summary>
internal static class EditorDebugRender
{
    private const int Width = 1100;
    private const int Height = 720;

    public static void Run(string output, double scale = 1, int width = Width, string variant = "")
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            var shared = new SharedSettings(new SettingsStore(layout));
            CheckThatSelectingChangesNothing(layout, shared);

            var (window, vm) = Open(layout, shared, BuildDocument(), width);
            vm.Select(["rect"]);
            vm.Grid.Visible = variant.Length == 0;
            Layout(window, width);
            window.Surface.ApplyDpi(scale);
            if (variant == "drag") window.Surface.LiveFrameAbovePixels = 0;
            window.Surface.FlushRender();
            Layout(window, width);
            Prepare(vm, variant);
            Layout(window, width);
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (!vm.EffectsPanel.PreviewIdle.IsCompleted && waited.ElapsedMilliseconds < 5000)
            {
                Thread.Sleep(20);
                Dispatcher.UIThread.RunJobs();
            }
            window.Surface.FlushRender();
            using var target = new RenderTargetBitmap(new PixelSize((int)Math.Round(width * scale), (int)Math.Round(Height * scale)), new Vector(96 * scale, 96 * scale));
            var picture = Layout(window, width);
            target.Render(picture);
            if (variant == "grid") RenderOver(target, new GridOptionsPanel { DataContext = vm.Grid }, window, width);
            target.Save(output, new PngBitmapEncoderOptions());
        }
        finally
        {
            try { Directory.Delete(root, true); }
            catch (IOException) { }
        }
    }

    /// <summary>A drop-down is its own popup window: draw its content where it would open.</summary>
    private static void RenderOver(RenderTargetBitmap target, Control content, EditorWindow window, int width)
    {
        var root = (Control)window.GetVisualChildren().Single();
        var holder = new Border
        {
            Child = content, Background = Avalonia.Media.Brushes.White, BorderBrush = Avalonia.Media.Brushes.Silver,
            BorderThickness = new Avalonia.Thickness(1), Padding = new Avalonia.Thickness(12), Margin = new Avalonia.Thickness(width - 330, 90, 0, 0),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        ((Panel)root).Children.Add(holder);
        Grid.SetRowSpan(holder, 5);
        Layout(window, width);
        target.Render(root);
    }

    /// <summary>The state each variant of the switch shows.</summary>
    private static void Prepare(EditorViewModel vm, string variant)
    {
        switch (variant)
        {
            case "effects":
                vm.ClearSelection();
                vm.Mutate(d =>
                {
                    d.Effects.Border = BorderStyle.Shadowed;
                    d.Effects.BorderWidth = 3;
                    d.Effects.CornerRadius = 24;
                    d.Effects.Margin = 30;
                    d.Effects.Watermark = new WatermarkSettings { Text = "Entwurf", Color = "#1F5C3A" };
                });
                vm.EffectsPanel.IsOpen = true;
                break;
            case "pipette": // the colour picker with its loupe over the blue polygon line
                vm.ClearSelection();
                vm.BeginEyedropper(_ => { });
                vm.CanvasMode?.OnMove(new Spruce.Core.Geometry.Point(190, 100));
                break;
            case "drag": // held in the middle of a drag, drawn the way very large captures are
                vm.ClearSelection();
                vm.BeginGesture();
                vm.Mutate(d => d.Objects.OfType<RectObject>().First().Bounds = new Spruce.Core.Geometry.Rect(120, 330, 260, 110));
                break;
            case "grid": // the grid on, the drop-down of its options laid over the picture
                vm.Grid.Visible = true;
                break;
            case "text": // the in-place text editor, open over the text box
                vm.Select(["text"]);
                vm.RequestTextEdit("text", false);
                break;
            case "step":
                vm.Mutate(d => ((StepObject)d.Objects.First(o => o.Id == "s3")).ContinueAt = 5);
                vm.Select(["s3"]);
                break;
            case "crop":
                vm.ClearSelection();
                vm.BeginCrop();
                Drag(vm, (60, 40), (520, 360));
                break;
            case "polygon":
                vm.ActiveTool = vm.Tools.First(t => t.Id == "polygon");
                foreach (var (x, y) in new[] { (380.0, 60.0), (520.0, 90.0), (470.0, 180.0) })
                    Click(vm, x, y);
                vm.CanvasMode?.OnMove(new Spruce.Core.Geometry.Point(360, 150));
                break;
        }
    }

    private static void Drag(EditorViewModel vm, (double X, double Y) from, (double X, double Y) to)
    {
        vm.CanvasMode?.OnPress(new Spruce.Core.Geometry.Point(from.X, from.Y));
        vm.CanvasMode?.OnMove(new Spruce.Core.Geometry.Point(to.X, to.Y));
        vm.CanvasMode?.OnRelease(new Spruce.Core.Geometry.Point(to.X, to.Y));
    }

    private static void Click(EditorViewModel vm, double x, double y)
    {
        var p = new Spruce.Core.Geometry.Point(x, y);
        if (vm.CanvasMode is { } mode)
        {
            mode.OnPress(p);
            mode.OnRelease(p);
        }
        else
        {
            vm.ActiveTool.OnPress(vm, p);
            vm.ActiveTool.OnRelease(vm, p);
        }
    }

    /// <summary>A window on a new capture with this document, laid out but never shown.</summary>
    private static (EditorWindow Window, EditorViewModel Model) Open(PathLayout layout, SharedSettings shared, AnnotationDocument document, int width)
    {
        var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        string id;
        using (var capture = DrawCapture()) id = store.Add(capture, DateTimeOffset.Now);
        store.GetOrCreateSidecar(id); // creates .src.png and an empty sidecar
        File.WriteAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), AnnotationJson.Serialize(document));
        var vm = EditorViewModel.Load(layout, WorkspaceRegistry.DefaultWorkspace, id,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));
        var window = new EditorWindow(vm, shared);
        Layout(window, width);
        return (window, vm);
    }

    /// <summary>A window that is never shown is not laid out by Avalonia: style it and lay out its template ourselves.</summary>
    internal static Control Layout(Window window, int width, int height = Height)
    {
        Dispatcher.UIThread.RunJobs();
        window.ApplyStyling();
        window.ApplyTemplate();
        var root = (Control)window.GetVisualChildren().Single();
        var size = new Size(width, height);
        // presenters create their children while laying out: go again until nothing new appears
        for (int pass = 0, seen = -1; pass < 10 && seen != root.GetVisualDescendants().Count(); pass++)
        {
            seen = root.GetVisualDescendants().Count();
            foreach (var presenter in root.GetSelfAndVisualDescendants().OfType<ContentPresenter>().ToList()) presenter.UpdateChild();
            foreach (var control in root.GetSelfAndVisualDescendants().OfType<Control>().ToList()) control.InvalidateMeasure();
            root.Measure(size);
            root.Arrange(new Rect(size));
            Dispatcher.UIThread.RunJobs();
        }
        Console.WriteLine($"Layout: {root.GetVisualDescendants().Count()} Elemente");
        return root;
    }

    /// <summary>
    /// Controls that limit a value (slider, list) must not write their limit back: looking at an object is no change. Needs real
    /// controls, so it lives here and not in the tests.
    /// </summary>
    private static void CheckThatSelectingChangesNothing(PathLayout layout, SharedSettings shared)
    {
        var document = new AnnotationDocument { Source = "x.src.png" };
        document.Objects.AddRange(
        [
            new RectObject { Id = "r", Bounds = new Spruce.Core.Geometry.Rect(5, 5, 60, 40), Width = 60, CornerRadius = 80, Color = "#123456" },
            new TextObject { Id = "t", Bounds = new Spruce.Core.Geometry.Rect(70, 5, 90, 40), Text = "x", FontFamily = "Comic Sans MS", FontSize = 200 },
            new CalloutObject { Id = "c", Bounds = new Spruce.Core.Geometry.Rect(70, 60, 90, 40), Text = "y", Tail = new Spruce.Core.Geometry.Point(40, 120), Opacity = 2 },
            new StepObject { Id = "s", At = new Spruce.Core.Geometry.Point(150, 150) },
            new ObfuscateObject { Id = "o", Bounds = new Spruce.Core.Geometry.Rect(200, 5, 60, 40), Strength = 100 },
            new ArrowObject { Id = "a", From = new Spruce.Core.Geometry.Point(200, 100), To = new Spruce.Core.Geometry.Point(300, 120) },
        ]);
        document.Effects.Border = BorderStyle.Simple;
        document.Effects.BorderWidth = 60;
        document.Effects.CornerRadius = 200;
        document.Effects.Margin = 500;
        document.Effects.Watermark = new WatermarkSettings { Text = "x", FontSize = 200, Opacity = 2 };
        var (window, vm) = Open(layout, shared, document, Width);
        var before = AnnotationJson.Serialize(vm.Document);
        foreach (var id in new[] { "r", "t", "c", "s", "o", "a", "r" })
        {
            vm.Select([id]);
            Layout(window, Width);
        }
        vm.ClearSelection();
        vm.EffectsPanel.IsOpen = true;
        Layout(window, Width);
        var unchanged = before == AnnotationJson.Serialize(vm.Document) && !vm.IsDirty;
        Console.WriteLine(unchanged ? "Auswählen ändert nichts: ok" : "FEHLER: Auswählen ändert das Dokument:\n" + AnnotationJson.Serialize(vm.Document));
        if (!unchanged) Environment.ExitCode = 1;
    }

    /// <summary>One of each object type, laid out so nothing hides anything else.</summary>
    private static AnnotationDocument BuildDocument()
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
