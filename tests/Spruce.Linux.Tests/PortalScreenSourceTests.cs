using SkiaSharp;
using Spruce.Core.Imaging;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class PortalScreenSourceTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-shot-").FullName;
    private readonly string runtime;

    public PortalScreenSourceTests() => runtime = Directory.CreateDirectory(Path.Combine(temp, "run")).FullName;

    public void Dispose() => Directory.Delete(temp, recursive: true);

    private string PortalFile(byte[] content)
    {
        var path = Path.Combine(temp, "Bildschirmfoto Ü 1.png");
        File.WriteAllBytes(path, content);
        return path;
    }

    private static byte[] Png()
    {
        using var bitmap = new SKBitmap(7, 5);
        bitmap.Erase(SKColors.Red);
        return PngExporter.Encode(bitmap);
    }

    [Fact]
    public void Portaldatei_WirdUebernommen_UndNachDisposeIstNichtsMehrDa()
    {
        var source = PortalFile(Png());

        var shot = PortalScreenSource.Take(new Uri(source), runtime);

        Assert.NotNull(shot);
        Assert.Equal((7, 5), (shot.Image.Width, shot.Image.Height));
        Assert.False(File.Exists(source));
        Assert.StartsWith(runtime, shot.Path);
        Assert.True(File.Exists(shot.Path));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(shot.Path));
        shot.Dispose();
        Assert.Empty(Directory.GetFiles(runtime));
    }

    [Fact]
    public void KeinPng_LiefertNull_UndDieDateiBleibtUnberuehrt()
    {
        var source = PortalFile([1, 2, 3]);

        Assert.Null(PortalScreenSource.Take(new Uri(source), runtime));
        // whatever it is, it is not a screenshot: never move or delete it
        Assert.Equal([1, 2, 3], File.ReadAllBytes(source));
        Assert.Empty(Directory.GetFiles(runtime));
    }

    [Fact]
    public void Liegengebliebenes_BeendeterProzesse_WirdAufgeraeumt()
    {
        var dead = Path.Combine(runtime, $"spruce-shot-{int.MaxValue}-abc.png");
        var deadClip = Path.Combine(runtime, $"spruce-clip-{int.MaxValue}.png");
        var alive = Path.Combine(runtime, $"spruce-shot-{Environment.ProcessId}-abc.png");
        var deadRaw = Path.Combine(runtime, $"spruce-shot-{int.MaxValue}-abc.raw"); // the whole screen, unencoded
        var other = Path.Combine(runtime, "anderes.png");
        foreach (var file in new[] { dead, deadClip, deadRaw, alive, other }) File.WriteAllText(file, "x");

        RuntimeFiles.SweepStale(runtime);

        Assert.Equal(new[] { other, alive }.Order(), Directory.GetFiles(runtime).Order());
        RuntimeFiles.DeleteOwn(runtime);
        Assert.Equal([other], Directory.GetFiles(runtime));
    }

    [Fact]
    public void FremdeAdresse_LiefertNull() =>
        Assert.Null(PortalScreenSource.Take(new Uri("https://example.invalid/x.png"), runtime));
}
