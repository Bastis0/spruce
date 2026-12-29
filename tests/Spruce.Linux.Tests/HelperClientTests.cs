using System.Diagnostics;
using Spruce.Core.Geometry;
using Spruce.Linux.Capture;

namespace Spruce.Linux.Tests;

// The helper is played by small shell scripts; Windows has no sh, and the helper only exists on Linux.
public sealed class HelperClientTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-helper-").FullName;

    public void Dispose() => Directory.Delete(temp, recursive: true);

    private int starts;

    private HelperClient Client(string script, int readyMs = 2000, int silenceMs = 15000) => new(() =>
    {
        starts++;
        var info = new ProcessStartInfo("sh");
        info.ArgumentList.Add("-c");
        info.ArgumentList.Add(script);
        return info;
    }, TimeSpan.FromMilliseconds(readyMs), TimeSpan.FromMilliseconds(silenceMs));

    private const string Answers = """
        while read -r cmd rest; do
          case $cmd in
            show) echo @ready; echo "@select 1 2 3 4";;
            clip|clipimage) echo "$cmd $rest" >> "$LOG"; echo @clipped;;
          esac
        done
        """;

    [Fact]
    public async Task Auswahl_WirdGelesen_UndDerHelferBleibt()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client(Answers);

        Assert.Equal(new PixelRect(1, 2, 3, 4), await client.SelectAsync("/tmp/a b.png"));
        Assert.Equal(new PixelRect(1, 2, 3, 4), await client.SelectAsync("/tmp/a b.png"));
        Assert.Equal(1, starts);
    }

    [Fact]
    public async Task Abbruch_LiefertNull()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; echo @ready; echo @cancel; read y");

        Assert.Null(await client.SelectAsync("x"));
    }

    // a failure must not look like a cancel: the user would press the key and see nothing at all
    [Theory]
    [InlineData("read x; echo @ready; echo Unsinn; echo @select 1; read y")]
    [InlineData("read x; echo @failed; read y")]
    [InlineData("read x; exit 1")]
    public async Task MuellOderAbsturz_IstEinFehler(string script)
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client(script);

        await Assert.ThrowsAnyAsync<Exception>(() => client.SelectAsync("x"));
    }

    [Fact]
    public async Task OhneReady_WirdDerHelferBeendet_UndSpaeterNeuGestartet()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; sleep 30", readyMs: 200);
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<Exception>(() => client.SelectAsync("x"));
        await Assert.ThrowsAnyAsync<Exception>(() => client.SelectAsync("x"));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
        Assert.Equal(2, starts);
    }

    [Fact]
    public async Task NachReady_LaeuftKeineFrist()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; echo @ready; sleep 0.6; echo '@select 0 0 5 5'; read y", readyMs: 200);

        Assert.Equal(new PixelRect(0, 0, 5, 5), await client.SelectAsync("x"));
    }

    [Fact]
    public async Task HaengtDerHelferNachReady_WirdErBeendet()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; echo @ready; sleep 30", silenceMs: 400);
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<Exception>(() => client.SelectAsync("x"));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task SolangeErSichMeldet_DarfDieAuswahlDauern()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; echo @ready; for i in 1 2 3 4 5 6; do sleep 0.2; echo @alive; done; echo '@select 0 0 5 5'; read y", silenceMs: 700);

        Assert.Equal(new PixelRect(0, 0, 5, 5), await client.SelectAsync("x"));
    }

    [Fact]
    public async Task Zwischenablage_MitUndOhneDateiverweis()
    {
        if (OperatingSystem.IsWindows()) return;
        var log = Path.Combine(temp, "log");
        using var client = Client($"LOG='{log}'\n{Answers}");

        Assert.True(await client.SetClipboardAsync("/a b/Ü.png", withFileReference: true));
        Assert.True(await client.SetClipboardAsync("/tmp/x.png", withFileReference: false));
        Assert.Equal(["clip /a b/Ü.png", "clipimage /tmp/x.png"], File.ReadAllLines(log));
    }

    [Fact]
    public async Task Zwischenablage_Fehlschlag_LiefertFalse()
    {
        if (OperatingSystem.IsWindows()) return;
        using var client = Client("read x; echo @clipfailed; read y");

        Assert.False(await client.SetClipboardAsync("x", withFileReference: true));
    }
}
