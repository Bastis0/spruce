using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SkiaSharp;
using Spruce.Core.Imaging;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class KWinScreenSourceTests : IDisposable
{
    private readonly string runtime = Directory.CreateTempSubdirectory("spruce-kwin-").FullName;

    public void Dispose() => Directory.Delete(runtime, recursive: true);

    // 3 x 2 pixels, one padded row: red green blue / blue green red, byte order R G B X (QImage format 16)
    private static readonly byte[] Rgbx =
    [
        255, 0, 0, 255,  0, 255, 0, 255,  0, 0, 255, 255,  9, 9, 9, 9,
        0, 0, 255, 255,  0, 255, 0, 255,  255, 0, 0, 255,  9, 9, 9, 9,
    ];

    /// <summary>Behaves like KWin: answers at once and writes the pixels into the handle afterwards.</summary>
    private static Func<SafeHandle, Task<KWinPicture>> KWin(KWinPicture answer, byte[] data) => handle =>
    {
        var added = false;
        handle.DangerousAddRef(ref added);
        var copy = new SafePipeHandle(handle.DangerousGetHandle(), ownsHandle: false);
        var writer = new AnonymousPipeClientStream(PipeDirection.Out, copy);
        _ = Task.Run(() =>
        {
            try { writer.Write(data); }
            catch (IOException) { }
            finally { writer.Dispose(); handle.DangerousRelease(); }
        });
        return Task.FromResult(answer);
    };

    [Fact]
    public async Task Rohpixel_WerdenZumBild_UndFuerDenHelferAbgelegt()
    {
        using var source = new KWinScreenSource(runtime, KWin(new("raw", 3, 2, 16, 16), Rgbx));

        var shot = await source.CaptureAsync();

        Assert.NotNull(shot);
        Assert.Equal((3, 2), (shot.Image.Width, shot.Image.Height));
        Assert.Equal(SKColors.Red, shot.Image.GetPixel(0, 0));
        Assert.Equal(SKColors.Red, shot.Image.GetPixel(2, 1));
        Assert.StartsWith(runtime, shot.Path);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(shot.Path));
        using (var loaded = RawShot.Load(shot.Path))
        {
            Assert.Equal(SKColors.Green.WithGreen(255), loaded.GetPixel(1, 0));
            Assert.Equal(SKColors.Blue, loaded.GetPixel(0, 1));
        }
        // the saved capture is cut from this picture and written as PNG
        using var cut = new SKBitmap();
        Assert.True(shot.Image.ExtractSubset(cut, SKRectI.Create(2, 0, 1, 2)));
        using var png = SKBitmap.Decode(PngExporter.Encode(cut));
        Assert.Equal((SKColors.Blue, SKColors.Red), (png.GetPixel(0, 0), png.GetPixel(0, 1)));
        shot.Dispose();
        Assert.Empty(Directory.GetFiles(runtime));
    }

    [Fact]
    public void PortalPng_LiestDerHelferAuch()
    {
        var path = Path.Combine(runtime, "portal.png");
        using (var bitmap = new SKBitmap(7, 5))
        {
            bitmap.Erase(SKColors.Red);
            File.WriteAllBytes(path, PngExporter.Encode(bitmap));
        }

        using var loaded = RawShot.Load(path);

        Assert.Equal((7, 5, SKColors.Red), (loaded.Width, loaded.Height, loaded.GetPixel(6, 4)));
    }

    [Fact]
    public async Task BgraFormat_WirdRichtigGelesen()
    {
        using var source = new KWinScreenSource(runtime, KWin(new("raw", 1, 1, 4, 6), [0, 0, 255, 255]));

        using var shot = await source.CaptureAsync();

        Assert.Equal(SKColors.Red, shot!.Image.GetPixel(0, 0));
    }

    [Theory]
    [InlineData("raw", 3, 2, 16, 99)]  // a format we do not know
    [InlineData("png", 3, 2, 16, 16)]
    [InlineData("raw", 3, 2, 8, 16)]   // rows shorter than the picture
    [InlineData("raw", 0, 2, 16, 16)]
    [InlineData("raw", 3, 3, 16, 16)]  // fewer pixels than announced
    public async Task Unbrauchbares_LiefertNull_UndHinterlaesstNichts(string type, int width, int height, int stride, int format)
    {
        using var source = new KWinScreenSource(runtime, KWin(new(type, width, height, stride, format), Rgbx));

        Assert.Null(await source.CaptureAsync());
        Assert.Empty(Directory.GetFiles(runtime));
    }

    [Fact]
    public async Task AbgelehnterAufruf_LiefertNull()
    {
        using var source = new KWinScreenSource(runtime, _ => throw new InvalidOperationException("NoAuthorized"));

        Assert.Null(await source.CaptureAsync());
    }

    private sealed class Fixed(Shot? shot) : IScreenSource
    {
        public int Calls;
        public Task<Shot?> CaptureAsync() { Calls++; return Task.FromResult(shot); }
    }

    [Fact]
    public async Task Rueckfall_NurWennDerErsteWegNichtsLiefert()
    {
        using var picture = new Shot(new SKBitmap(1, 1), Path.Combine(runtime, "fehlt"));
        var second = new Fixed(picture);

        using var direct = new FallbackScreenSource(new Fixed(picture), second);
        Assert.Same(picture, await direct.CaptureAsync());
        Assert.Equal(0, second.Calls);

        using var fallback = new FallbackScreenSource(new Fixed(null), second);
        Assert.Same(picture, await fallback.CaptureAsync());
        Assert.Equal(1, second.Calls);
    }
}
