using System.IO.Pipes;
using System.Runtime.InteropServices;
using SkiaSharp;
using Tmds.DBus.Protocol;

namespace Spruce.Linux.Platform;

/// <summary>What KWin says about the pixels it is about to write.</summary>
public sealed record KWinPicture(string Type, int Width, int Height, int Stride, int Format);

/// <summary>
/// The fast way under KDE: KWin writes the plain pixels of all monitors into a pipe. The portal has KDE encode the same
/// picture as a PNG first, which takes seconds on several large monitors. Null whenever KWin is not there or refuses;
/// the caller then takes the portal.
/// </summary>
public sealed class KWinScreenSource(string runtimeDir, Func<SafeHandle, Task<KWinPicture>>? call = null) : IScreenSource, IDisposable
{
    private const string Name = "org.kde.KWin.ScreenShot2", Object = "/org/kde/KWin/ScreenShot2";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private DBusConnection? connection;
    private bool reported;

    public async Task<Shot?> CaptureAsync()
    {
        var pipe = new AnonymousPipeServerStream(PipeDirection.In);
        SKBitmap? image = null;
        Task? reading = null;
        var target = Path.Combine(runtimeDir, $"spruce-shot-{Environment.ProcessId}-{Guid.NewGuid():N}.raw");
        try
        {
            var picture = await (call ?? CallKWinAsync)(pipe.ClientSafePipeHandle).WaitAsync(Timeout);
            pipe.DisposeLocalCopyOfClientHandle(); // KWin has its own: only then does the pipe end
            image = Allocate(picture);
            var pixels = image;
            reading = Task.Run(() => pipe.ReadExactly(pixels.GetPixelSpan()));
            await reading.WaitAsync(Timeout);
            RawShot.Save(target, image);
            var shot = new Shot(image, target);
            image = null; // the caller's now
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

    private async Task<KWinPicture> CallKWinAsync(SafeHandle pipe)
    {
        if (connection is null)
        {
            var fresh = new DBusConnection(DBusAddress.Session!);
            await fresh.ConnectAsync();
            connection = fresh;
        }
        var writer = connection.GetMessageWriter();
        writer.WriteMethodCallHeader(Name, Object, Name, "CaptureWorkspace", "a{sv}h");
        writer.WriteDictionary(new Dictionary<string, VariantValue>
        {
            ["native-resolution"] = VariantValue.Bool(true), // as the portal does
            ["include-cursor"] = VariantValue.Bool(true),    // as the portal does
            ["hide-caller-windows"] = VariantValue.Bool(false), // our editor and workspace belong in the picture
        });
        writer.WriteHandle(pipe);
        var message = writer.CreateMessage();
        writer.Dispose();
        return await connection.CallMethodAsync(message, static (Message reply, object? _) =>
        {
            var values = reply.GetBodyReader().ReadDictionaryOfStringToVariantValue();
            return new KWinPicture(values["type"].GetString(), (int)values["width"].GetUInt32(),
                (int)values["height"].GetUInt32(), (int)values["stride"].GetUInt32(), (int)values["format"].GetUInt32());
        }, null);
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
