#if DEBUG
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Workspace;

/// <summary>
/// <c>--debug-render-workspace out.png [scale [confirm|rename|empty|search]]</c>: a throw-away workspace with captures of
/// several days, two of them selected, the whole window without ever showing it.
/// </summary>
internal static class WorkspaceDebugRender
{
    private const int Width = 960;
    private const int Height = 640;

    private sealed class NoClipboard : IClipboardTarget
    {
        public Task<bool> SetCaptureAsync(byte[] png, string? filePath) => Task.FromResult(false);
    }

    public static void Run(string output, double scale = 1, string variant = "")
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            var shared = new SharedSettings(new SettingsStore(layout));
            WorkspaceRegistry.Create(layout, "Anleitungen");
            var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
            var now = DateTimeOffset.Now;
            string? edited = null;
            if (variant != "empty")
                foreach (var (age, index) in new[] { 0.0, 0.01, 0.02, 1, 1.01, 9, 9.01, 9.02, 9.03, 9.04, 40, 40.01 }.Select((a, i) => (a, i)))
                {
                    using var picture = Picture(index);
                    var id = store.Add(picture, now.AddDays(-age).AddSeconds(-index));
                    if (index == 1) edited = id;
                }
            if (edited is not null) store.GetOrCreateSidecar(edited);

            var vm = new WorkspaceViewModel(layout, shared, WorkspaceRegistry.DefaultWorkspace, _ => { }, PermanentFileRemover.Instance,
                new NoClipboard(), new WorkspaceActions((_, _) => { }, (_, _) => false, (_, _) => { }));
            Pump(vm.RefreshAsync());
            var window = new WorkspaceWindow(vm, null);
            window.BuildAllRows();
            EditorDebugRender.Layout(window, Width, Height);
            if (vm.Items.Count > 3)
            {
                vm.Items[0].IsSelected = true;
                vm.Items[2].IsSelected = true;
            }
            switch (variant)
            {
                case "confirm": vm.DeleteCommand.Execute(null); break;
                case "rename": vm.Items[2].IsSelected = false; vm.BeginRename(); break;
                case "search": vm.SearchText = "nichts davon"; vm.ApplyFilterNow(); break;
                case "large": vm.ThumbnailPixels = 260; break;
            }
            window.UpdateRows();
            EditorDebugRender.Layout(window, Width, Height);
            Pump(vm.LoadAllThumbnailsAsync());
            var waited = System.Diagnostics.Stopwatch.StartNew(); // loads already started by the window are not in that task
            while (vm.Items.Any(i => i.Thumbnail is null) && waited.ElapsedMilliseconds < 5000)
            {
                Thread.Sleep(20);
                Dispatcher.UIThread.RunJobs();
            }
            Console.WriteLine($"Vorschaubilder: {vm.Items.Count(i => i.Thumbnail is not null)} von {vm.Items.Count}");
            var content = EditorDebugRender.Layout(window, Width, Height);
            using var target = new RenderTargetBitmap(new PixelSize((int)Math.Round(Width * scale), (int)Math.Round(Height * scale)), new Vector(96 * scale, 96 * scale));
            target.Render(content);
            target.Save(output, new PngBitmapEncoderOptions());
            window.Detach();
        }
        finally
        {
            try { Directory.Delete(root, true); }
            catch (IOException) { }
        }
    }

    private static void Pump(Task task)
    {
        while (!task.IsCompleted)
        {
            Thread.Sleep(5);
            Dispatcher.UIThread.RunJobs();
        }
        task.GetAwaiter().GetResult();
    }

    private static SKBitmap Picture(int index)
    {
        var bitmap = new SKBitmap(index % 3 == 0 ? 640 : 400, index % 3 == 1 ? 420 : 300);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColor.FromHsv(index * 47 % 360, 45, 70) };
        canvas.DrawRect(0, 0, bitmap.Width, 48, paint);
        canvas.DrawRect(40, 90, bitmap.Width - 80, 30, paint);
        canvas.DrawRect(40, 150, bitmap.Width / 2, 30, paint);
        return bitmap;
    }
}
#endif
