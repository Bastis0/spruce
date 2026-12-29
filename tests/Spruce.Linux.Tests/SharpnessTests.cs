using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SkiaSharp;
using Spruce.Core.Geometry;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

/// <summary>With several scalings KWin draws the whole desktop at the largest one; a monitor below it gets its own picture.</summary>
public sealed class SharpnessTests : IDisposable
{
    private readonly string runtime = Directory.CreateTempSubdirectory("spruce-sharp-").FullName;

    public void Dispose() => Directory.Delete(runtime, recursive: true);

    private const string Support = """
        Screens
        =======
        Number of Screens: 3

        Screen 0:
        ---------
        Name: eDP-1
        Enabled: 1
        Geometry: 6000,267,1875x1173
        Physical size: 310x200mm
        Scale: 1.6
        Refresh Rate: 120001

        Screen 1:
        ---------
        Name: DP-4
        Enabled: 1
        Geometry: 2560,130,3440x1440
        Scale: 1

        Screen 2:
        ---------
        Name: DP-5
        Enabled: 1
        Geometry: -10,0,2560x1440
        Scale: 1

        Compositing
        ===========
        Scale: 7
        """;

    [Fact]
    public void Monitore_AusDenAngabenVonKWin() =>
        Assert.Equal(
            [new KWinOutput("eDP-1", 6000, 267, 1875, 1173, 1.6), new("DP-4", 2560, 130, 3440, 1440, 1), new("DP-5", -10, 0, 2560, 1440, 1)],
            KWinOutputs.Parse(Support));

    [Theory]
    [InlineData("")]
    [InlineData("Number of Screens: 2\nScreen 0:\nName: A\nGeometry: 0,0,10x10\nScale: 1\n")] // one is missing
    [InlineData("Number of Screens: 1\nScreen 0:\nName: A\nGeometry: irgendwo\nScale: 1\n")]
    public void UnverstandeneAngaben_ErgebenNichts(string text) => Assert.Empty(KWinOutputs.Parse(text));

    private static SKBitmap Filled(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        return bitmap;
    }

    // A: 10 x 10 at scale 1, B: 10 x 10 at scale 2 to its right -> the desktop picture is 40 x 20, all of it blue
    private Shot TwoScreens()
    {
        var native = Filled(10, 10, SKColors.Red);
        native.SetPixel(2, 3, SKColors.Lime);
        return new Shot(Filled(40, 20, SKColors.Blue), Path.Combine(runtime, "fehlt"), [new NativeScreen(0, 0, 20, 20, 0.5, native)]);
    }

    private static (int W, int H, SKColor First) Cut(Shot shot, PixelRect region)
    {
        using var cut = new SKBitmap();
        Assert.True(shot.Extract(cut, region));
        return (cut.Width, cut.Height, cut.GetPixel(0, 0));
    }

    [Fact]
    public void Ausschnitt_AufDemKleinerSkaliertenMonitor_KommtAusSeinemEigenenBild()
    {
        using var shot = TwoScreens();

        Assert.Equal((10, 10, SKColors.Red), Cut(shot, new PixelRect(0, 0, 20, 20)));
        Assert.Equal((4, 5, SKColors.Lime), Cut(shot, new PixelRect(4, 6, 8, 10)));
        Assert.Equal((1, 1, SKColors.Red), Cut(shot, new PixelRect(19, 19, 1, 1)));
        Assert.Equal((10, 10, SKColors.Red), Cut(shot, new PixelRect(0, 0, 21, 20))); // a pixel of rounding
    }

    [Fact]
    public void Ausschnitt_UeberZweiMonitore_OderAufDemGroessten_KommtAusDemGesamtbild()
    {
        using var shot = TwoScreens();

        Assert.Equal((20, 20, SKColors.Blue), Cut(shot, new PixelRect(20, 0, 20, 20)));
        Assert.Equal((30, 10, SKColors.Blue), Cut(shot, new PixelRect(5, 0, 30, 10)));
    }

    private static Task<KWinPicture> Write(SafeHandle handle, int width, int height, double scale, SKColor color)
    {
        var added = false;
        handle.DangerousAddRef(ref added);
        var writer = new AnonymousPipeClientStream(PipeDirection.Out, new SafePipeHandle(handle.DangerousGetHandle(), ownsHandle: false));
        _ = Task.Run(() =>
        {
            var data = new byte[width * height * 4];
            for (var i = 0; i < data.Length; i += 4) (data[i], data[i + 1], data[i + 2], data[i + 3]) = (color.Red, color.Green, color.Blue, 255);
            try { writer.Write(data); }
            catch (IOException) { }
            finally { writer.Dispose(); handle.DangerousRelease(); }
        });
        return Task.FromResult(new KWinPicture("raw", width, height, width * 4, 16, scale));
    }

    private static string Outputs(params (string Name, int X, int Width, string Scale)[] screens) =>
        $"Number of Screens: {screens.Length}\n" + string.Concat(screens.Select((s, i) =>
            $"Screen {i}:\nName: {s.Name}\nEnabled: 1\nGeometry: {s.X},0,{s.Width}x10\nScale: {s.Scale}\n\n"));

    private KWinScreenSource Source(string outputs, Func<string, SafeHandle, Task<KWinPicture>> screen) => new(runtime,
        pipe => Write(pipe, 40, 20, 2, SKColors.Blue), () => Task.FromResult(outputs), screen);

    [Fact]
    public async Task Aufnahme_HoltNurDieKleinerSkaliertenMonitoreEinzeln()
    {
        var asked = new List<string>();
        using var source = Source(Outputs(("A", 0, 10, "1"), ("B", 10, 10, "2")), (name, pipe) =>
        {
            asked.Add(name);
            return Write(pipe, 10, 10, 1, SKColors.Red);
        });

        using var shot = await source.CaptureAsync();

        Assert.Equal(["A"], asked);
        Assert.Equal((10, 10, SKColors.Red), Cut(shot!, new PixelRect(0, 0, 20, 20)));
        Assert.Equal((20, 20, SKColors.Blue), Cut(shot!, new PixelRect(20, 0, 20, 20)));
    }

    [Theory]
    [InlineData(9, 10)]  // the monitor's picture is not the announced size
    [InlineData(40, 20)]
    public async Task PasstDasMonitorbildNicht_GiltDasGesamtbild(int width, int height)
    {
        using var source = Source(Outputs(("A", 0, 10, "1"), ("B", 10, 10, "2")), (_, pipe) => Write(pipe, width, height, 1, SKColors.Red));

        using var shot = await source.CaptureAsync();

        Assert.Equal((20, 20, SKColors.Blue), Cut(shot!, new PixelRect(0, 0, 20, 20)));
    }

    [Fact]
    public async Task ScheitertDerMonitor_GibtEsTrotzdemEineAufnahme()
    {
        using var source = Source(Outputs(("A", 0, 10, "1"), ("B", 10, 10, "2")), (_, _) => throw new IOException("nein"));

        using var shot = await source.CaptureAsync();

        Assert.Equal((20, 20, SKColors.Blue), Cut(shot!, new PixelRect(0, 0, 20, 20)));
    }

    [Fact]
    public async Task PassenDieMonitoreNichtZumGesamtbild_GiltKeinEinzelbild()
    {
        using var source = Source(Outputs(("A", 0, 10, "1"), ("B", 10, 30, "2")), (_, pipe) => Write(pipe, 10, 10, 1, SKColors.Red));

        using var shot = await source.CaptureAsync();

        Assert.NotNull(shot);
        Assert.Empty(shot.Screens);
    }
}
