using System.Diagnostics;
using SkiaSharp;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class ColorPickTests : IDisposable
{
    private sealed class Screen(string folder) : IScreenSource
    {
        public Task<Shot?> CaptureAsync()
        {
            var path = Path.Combine(folder, "shot.png");
            File.WriteAllText(path, "x");
            return Task.FromResult<Shot?>(new Shot(new SKBitmap(10, 10), path));
        }
    }

    private sealed class Notes : INotifier, IClipboardTarget
    {
        public List<(string Text, bool Error)> Shown { get; } = [];
        public void Show(string text, bool isError) => Shown.Add((text, isError));
        public Task HideAsync() => Task.CompletedTask;
        public Task<bool> SetCaptureAsync(byte[] png, string? filePath) => Task.FromResult(true);
    }

    private readonly string root = TempDirectory.NewPath("spruce-pick");
    private readonly Notes notes = new();
    private readonly CaptureFlow flow;

    public ColorPickTests()
    {
        Directory.CreateDirectory(root);
        var layout = new PathLayout(root);
        flow = new CaptureFlow(layout, new SharedSettings(new SettingsStore(layout)), new Screen(root), _ => Task.FromResult<Spruce.Core.Geometry.PixelRect?>(null), notes, notes);
    }

    public void Dispose() => TempDirectory.Delete(root);

    [Theory]
    [InlineData("color #1F5C3A", true, "#1F5C3A")]
    [InlineData("cancel", true, null)]
    [InlineData("color rot", false, null)]
    [InlineData("select 0 0 5 5", false, null)]
    public void Antwort_DerFarbwahl(string line, bool understood, string? expected)
    {
        Assert.Equal(understood, OverlayProtocol.TryReadColor(line, out var hex));
        Assert.Equal(expected, hex);
        if (understood) Assert.Equal(line, OverlayProtocol.WriteColor(hex));
    }

    [Fact]
    public async Task Helfer_WaehltEineFarbe_UndLegtText_InDieZwischenablage()
    {
        if (OperatingSystem.IsWindows()) return;
        var script = "read a; echo \"got $a\" >&2; case \"$a\" in 'pick x') echo @ready; echo '@color #ABCDEF'; read b; [ \"$b\" = 'cliptext #ABCDEF' ] && echo @clipped || echo @clipfailed; read c;; esac";
        using var client = new HelperClient(() =>
        {
            var start = new ProcessStartInfo("sh");
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add(script);
            return start;
        }, TimeSpan.FromSeconds(2));

        Assert.Equal("#ABCDEF", await client.PickColorAsync("x"));
        Assert.True(await client.SetTextAsync("#ABCDEF"));
    }

    [Theory]
    [InlineData(true, "#ABCDEF kopiert", false)]
    [InlineData(false, "#ABCDEF – Zwischenablage nicht verfügbar", true)]
    public async Task Farbe_WirdKopiert_UndGemeldet(bool copies, string note, bool error)
    {
        await flow.PickColorAsync(_ => Task.FromResult<string?>("#ABCDEF"), _ => Task.FromResult(copies));

        Assert.Equal((note, error), Assert.Single(notes.Shown));
    }

    [Fact]
    public async Task Abbrechen_SagtNichts()
    {
        await flow.PickColorAsync(_ => Task.FromResult<string?>(null), _ => Task.FromResult(true));

        Assert.Empty(notes.Shown);
    }

    [Fact]
    public async Task WaehrendDerFarbwahl_GibtEsKeineAufnahme()
    {
        var choosing = new TaskCompletionSource<string?>();
        var picking = flow.PickColorAsync(_ => choosing.Task, _ => Task.FromResult(true));

        Assert.True(flow.Busy);
        Assert.False(await flow.RunAsync(CaptureSource.FullScreen));

        choosing.SetResult(null);
        await picking;
        Assert.False(flow.Busy);
    }
}
