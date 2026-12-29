using System.IO.Pipes;
using System.Runtime.InteropServices;
using SkiaSharp;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>What KWin says about the pixels it is about to write.</summary>
public sealed record KWinPicture(string Type, int Width, int Height, int Stride, int Format, double Scale = 1);

/// <summary>
/// The fast way under KDE: KWin writes the plain pixels of all monitors into a pipe. The portal has KDE encode the same
/// picture as a PNG first, which takes seconds on several large monitors. Null whenever KWin is not there or refuses;
/// the caller then takes the portal.
/// </summary>
public sealed class KWinScreenSource(
    string runtimeDir, Func<SafeHandle, Task<KWinPicture>>? call = null, Func<Task<string>>? outputs = null,
    Func<string, SafeHandle, Task<KWinPicture>>? screenCall = null) : IScreenSource, IDisposable
{
    private const string Name = "org.kde.KWin.ScreenShot2", Object = "/org/kde/KWin/ScreenShot2";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private DBusConnection? connection;
    private bool reported;
    private bool reportedScreens;

    public async Task<Shot?> CaptureAsync()
    {
        SKBitmap? image = null;
        List<NativeScreen> natives = [];
        var target = Path.Combine(runtimeDir, $"spruce-shot-{Environment.ProcessId}-{Guid.NewGuid():N}.raw");
        try
        {
            // the monitors first: their pictures are asked for together with the desktop's, so both show the same moment
            var monitors = await MonitorsAsync();
            var max = monitors.Count == 0 ? 0 : monitors.Max(m => m.Scale);
            var smaller = monitors.Where(m => m.Scale < max).ToList();
            var desktop = ReadAsync(call ?? (pipe => CallKWinAsync("CaptureWorkspace", null, pipe)));
            var own = smaller.Select(m => ReadMonitorAsync(m.Name)).ToList();

            (image, var scale) = await desktop;
            var pictures = await Task.WhenAll(own);
            natives = Fit(monitors, smaller, pictures, image, scale);
            RawShot.Save(target, image);
            var shot = new Shot(image, target, natives);
            image = null; // the caller's now
            natives = [];
            return shot;
        }
        catch (Exception ex)
        {
            if (!reported) AppLog.Write("Direkte Aufnahme über KWin nicht möglich, weiter über das Portal: " + ex.Message);
            reported = true;
            PortalScreenSource.TryDelete(target);
            Dispose(); // a broken connection must not stay for the next try
            return null;
        }
        finally
        {
            image?.Dispose();
            foreach (var native in natives) native.Image.Dispose();
        }
    }

    /// <summary>One picture from KWin through a pipe of its own.</summary>
    private static async Task<(SKBitmap Image, double Scale)> ReadAsync(Func<SafeHandle, Task<KWinPicture>> request)
    {
        var pipe = new AnonymousPipeServerStream(PipeDirection.In);
        SKBitmap? image = null;
        Task? reading = null;
        try
        {
            var picture = await request(pipe.ClientSafePipeHandle).WaitAsync(Timeout);
            pipe.DisposeLocalCopyOfClientHandle(); // KWin has its own: only then does the pipe end
            image = Allocate(picture);
            var pixels = image;
            reading = Task.Run(() => pipe.ReadExactly(pixels.GetPixelSpan()));
            await reading.WaitAsync(Timeout);
            image = null; // the caller's now
            return (pixels, picture.Scale);
        }
        finally
        {
            // a reader that still hangs must not lose its buffer: free it when it ends
            if (reading is { IsCompleted: false })
            {
                var (pixels, stream) = (image, pipe);
                _ = reading.ContinueWith(_ => { pixels?.Dispose(); stream.Dispose(); }, TaskScheduler.Default);
            }
            else
            {
                image?.Dispose();
                pipe.Dispose();
            }
        }
    }

    private async Task<IReadOnlyList<KWinOutput>> MonitorsAsync()
    {
        // a test that gives its own desktop picture has no KWin to ask
        if (outputs is null && call is not null) return [];
        try { return KWinOutputs.Parse(await (outputs ?? SupportInformationAsync)().WaitAsync(Timeout)); }
        catch (Exception ex)
        {
            ReportScreens(ex.Message);
            return [];
        }
    }

    private async Task<SKBitmap?> ReadMonitorAsync(string name)
    {
        try
        {
            var request = screenCall ?? ((monitor, pipe) => CallKWinAsync("CaptureScreen", monitor, pipe));
            return (await ReadAsync(pipe => request(name, pipe))).Image;
        }
        catch (Exception ex)
        {
            ReportScreens(ex.Message);
            return null;
        }
    }

    /// <summary>The monitor pictures that fit the desktop picture; the others are thrown away.</summary>
    private List<NativeScreen> Fit(IReadOnlyList<KWinOutput> monitors, IReadOnlyList<KWinOutput> smaller,
        IReadOnlyList<SKBitmap?> pictures, SKBitmap desktop, double scale)
    {
        var fitting = new List<NativeScreen>();
        if (smaller.Count == 0) return fitting;
        int left = monitors.Min(m => m.X), top = monitors.Min(m => m.Y);
        var whole = Close(desktop.Width, (monitors.Max(m => m.X + m.Width) - left) * scale)
            && Close(desktop.Height, (monitors.Max(m => m.Y + m.Height) - top) * scale);
        for (var i = 0; i < smaller.Count; i++)
        {
            var (monitor, picture) = (smaller[i], pictures[i]);
            if (picture is null) continue;
            if (whole && Close(picture.Width, monitor.Width * monitor.Scale) && Close(picture.Height, monitor.Height * monitor.Scale))
                fitting.Add(new NativeScreen((monitor.X - left) * scale, (monitor.Y - top) * scale,
                    monitor.Width * scale, monitor.Height * scale, monitor.Scale / scale, picture));
            else
            {
                ReportScreens($"Bild von {monitor.Name} passt nicht: {picture.Width}×{picture.Height}");
                picture.Dispose();
            }
        }
        return fitting;
    }

    // logical sizes are whole numbers, so scaled they are off by less than one pixel (1173 × 1.6 = 1876.8 is 1876)
    private static bool Close(int pixels, double expected) => Math.Abs(pixels - expected) < 1;

    private void ReportScreens(string reason)
    {
        if (!reportedScreens) AppLog.Write("Monitore nicht einzeln aufnehmbar, Ausschnitte kommen aus dem Gesamtbild: " + reason);
        reportedScreens = true;
    }

    private static SKBitmap Allocate(KWinPicture picture)
    {
        // QImage::Format numbers: what KWin may deliver
        var (color, alpha) = picture.Format switch
        {
            4 => (SKColorType.Bgra8888, SKAlphaType.Opaque),
            5 => (SKColorType.Bgra8888, SKAlphaType.Unpremul),
            6 => (SKColorType.Bgra8888, SKAlphaType.Premul),
            16 => (SKColorType.Rgb888x, SKAlphaType.Opaque),
            17 => (SKColorType.Rgba8888, SKAlphaType.Unpremul),
            18 => (SKColorType.Rgba8888, SKAlphaType.Premul),
            _ => throw new IOException($"Unbekanntes Bildformat {picture.Format}"),
        };
        var image = new SKBitmap();
        if (picture.Type == "raw" && picture.Width > 0 && picture.Height > 0 && picture.Stride >= picture.Width * 4L
            && (long)picture.Stride * picture.Height <= int.MaxValue
            && image.TryAllocPixels(new SKImageInfo(picture.Width, picture.Height, color, alpha), picture.Stride))
            return image;
        image.Dispose();
        throw new IOException($"Unbrauchbare Angaben: {picture}");
    }

    private readonly SemaphoreSlim connecting = new(1, 1);

    private async Task<DBusConnection> ConnectionAsync()
    {
        await connecting.WaitAsync();
        try
        {
            if (connection is null)
            {
                var fresh = new DBusConnection(DBusAddress.Session!);
                await fresh.ConnectAsync();
                connection = fresh;
            }
            return connection;
        }
        finally { connecting.Release(); }
    }

    /// <summary><paramref name="screen"/> names the monitor for CaptureScreen, null for the whole desktop.</summary>
    private async Task<KWinPicture> CallKWinAsync(string member, string? screen, SafeHandle pipe)
    {
        var bus = await ConnectionAsync();
        var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, Object, Name, member, screen is null ? "a{sv}h" : "sa{sv}h");
        if (screen is not null) writer.WriteString(screen);
        writer.WriteDictionary(new Dictionary<string, VariantValue>
        {
            ["native-resolution"] = VariantValue.Bool(true), // as the portal does
            ["include-cursor"] = VariantValue.Bool(true),    // as the portal does
            ["hide-caller-windows"] = VariantValue.Bool(false), // our editor and workspace belong in the picture
        });
        writer.WriteHandle(pipe);
        var message = writer.CreateMessage();
        writer.Dispose();
        return await bus.CallMethodAsync(message, static (Message reply, object? _) =>
        {
            var values = reply.GetBodyReader().ReadDictionaryOfStringToVariantValue();
            return new KWinPicture(values["type"].GetString(), (int)values["width"].GetUInt32(),
                (int)values["height"].GetUInt32(), (int)values["stride"].GetUInt32(), (int)values["format"].GetUInt32(),
                values.TryGetValue("scale", out var scale) ? scale.GetDouble() : 1);
        }, null);
    }

    private async Task<string> SupportInformationAsync()
    {
        var bus = await ConnectionAsync();
        var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader("org.kde.KWin", "/KWin", "org.kde.KWin", "supportInformation");
        var message = writer.CreateMessage();
        writer.Dispose();
        return await bus.CallMethodAsync(message, static (Message reply, object? _) => reply.GetBodyReader().ReadString(), null);
    }

    public void Dispose()
    {
        connection?.Dispose();
        connection = null;
    }
}

/// <summary>The first source that delivers; the second one is the way every desktop offers.</summary>
public sealed class FallbackScreenSource(IScreenSource first, IScreenSource second) : IScreenSource, IDisposable
{
    public async Task<Shot?> CaptureAsync() => await first.CaptureAsync() ?? await second.CaptureAsync();

    public void Dispose()
    {
        (first as IDisposable)?.Dispose();
        (second as IDisposable)?.Dispose();
    }
}
