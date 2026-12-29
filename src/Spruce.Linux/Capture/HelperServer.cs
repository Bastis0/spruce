using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using SkiaSharp;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using Spruce.Linux.Platform;
using PixelRect = Spruce.Core.Geometry.PixelRect;
using PixelPoint = Spruce.Core.Geometry.PixelPoint;

namespace Spruce.Linux.Capture;

/// <summary>
/// The resident X11 process (<c>spruce --helper</c>) behind <see cref="HelperClient"/>. Only under X11 can a window be
/// put on a chosen monitor, and only there may a process without a focused window fill the clipboard.
/// </summary>
internal sealed class HelperServer
{
    private readonly Window clipboardOwner = new(); // never shown
    private long clipboardSetAt = long.MinValue / 2;

    /// <summary>Serves commands from standard input until it closes.</summary>
    public async Task RunAsync()
    {
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        var next = Task.Run(input.ReadLine);
        while (await next is { } line)
        {
            next = Task.Run(input.ReadLine); // read ahead: the app may die while the overlay is open
            var space = line.IndexOf(' ');
            if (space < 0) continue;
            var (command, path) = (line[..space], line[(space + 1)..]);
            try
            {
                if (command == "show") Answer(OverlayProtocol.Write(await SelectAsync(path, next)));
                else if (command == "pick") Answer(OverlayProtocol.WriteColor(await PickAsync(path, next)));
                else if (command is "clip" or "clipimage" or "cliptext")
                {
                    if (command == "cliptext") await clipboardOwner.Clipboard!.SetTextAsync(path);
                    else await SetClipboardAsync(path, withFileReference: command == "clip");
                    clipboardSetAt = Environment.TickCount64;
                    Answer("clipped");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("X11-Helfer: " + command, ex);
                Answer(command is "show" or "pick" ? "failed" : "clipfailed");
            }
        }

        // The desktop's clipboard manager needs a moment to take the picture over: leaving at once loses it.
        var wait = clipboardSetAt + 300 - Environment.TickCount64;
        if (wait > 0) await Task.Delay((int)wait);
    }

    private static void Answer(string text)
    {
        Console.Out.WriteLine("@" + text);
        Console.Out.Flush();
    }

    private async Task SetClipboardAsync(string path, bool withFileReference)
    {
        var item = new DataTransferItem();
        item.Set(DataFormat.CreateBytesPlatformFormat("image/png"), await File.ReadAllBytesAsync(path));
        if (withFileReference && await clipboardOwner.StorageProvider.TryGetFileFromPathAsync(new Uri(path)) is { } file)
            item.Set(DataFormat.File, file);
        var data = new DataTransfer();
        data.Add(item);
        await clipboardOwner.Clipboard!.SetDataAsync(data);
    }

    private async Task<string?> PickAsync(string path, Task<string?> nextLine)
    {
        if (await SelectAsync(path, nextLine, pickColor: true) is not { } at) return null;
        using var picture = RawShot.Load(path);
        return PixelColor.HexAt(picture, at.X, at.Y);
    }

    private async Task<PixelRect?> SelectAsync(string path, Task<string?> nextLine, bool pickColor = false)
    {
        using var decoded = RawShot.Load(path);
        decoded.SetImmutable(); // so the image shares the pixels instead of copying a whole desktop
        using var shot = SKImage.FromBitmap(decoded);
        var screens = clipboardOwner.Screens.All;
        if (screens.Count == 0) throw new InvalidOperationException("Kein Bildschirm gemeldet");
        var bounds = screens.Select(s => new PixelRect(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height)).ToList();

        AppLog.Write("Überlagerung auf " + string.Join(", ", bounds.Select(b => $"{b.X},{b.Y} {b.W}×{b.H}")));

        // asynchronously: the windows must not be closed from inside their own pointer or key handler
        var chosen = new TaskCompletionSource<PixelRect?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var windows = new List<Window>();
        var views = new List<OverlayView>();
        var visible = false;
        _ = nextLine.ContinueWith(t => { if (t.IsCompletedSuccessfully && t.Result is null) chosen.TrySetResult(null); }, TaskScheduler.Default);
        try
        {
            for (var i = 0; i < screens.Count; i++)
            {
                var view = new OverlayView(shot, OverlayMapping.ScreenPart(bounds[i], bounds, shot.Width, shot.Height), pickColor);
                views.Add(view);
                view.Finished += r => chosen.TrySetResult(r);
                var window = new Window
                {
                    Title = "Spruce Aufnahme",
                    Content = view,
                    WindowDecorations = WindowDecorations.None,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Position = screens[i].Bounds.Position,
                    Width = 400,
                    Height = 300,
                };
                window.KeyDown += (_, e) => e.Handled = view.HandleKey(e.Key, e.KeyModifiers);
                window.Closed += (_, _) => chosen.TrySetResult(null);
                // switching to another program cancels; moving between our own monitor windows does not
                window.Deactivated += (_, _) => DispatcherTimer.RunOnce(
                    () => { if (visible && !windows.Any(w => w.IsActive)) chosen.TrySetResult(null); },
                    TimeSpan.FromMilliseconds(250));
                windows.Add(window);
                window.Show();
                window.WindowState = WindowState.FullScreen;
            }
            Dispatcher.UIThread.Post(() => { visible = true; Answer("ready"); }, DispatcherPriority.Background);
            // from the UI thread, so a frozen overlay stops saying it
            var alive = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => Answer("alive"));
            alive.Start();
            try { return await chosen.Task; }
            finally { alive.Stop(); }
        }
        finally
        {
            visible = false;
            foreach (var window in windows) window.Close();
            foreach (var view in views) view.Dispose();
        }
    }
}
