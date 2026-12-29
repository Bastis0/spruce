using SkiaSharp;
using Spruce.Core.Geometry;
using Spruce.Core.Imaging;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class CaptureFlowTests : IDisposable
{
    private sealed class Fake : IScreenSource, IClipboardTarget, INotifier
    {
        public string? ShotPath;
        public bool Refuse, ClipboardFails;
        public PixelRect? Selection = new(1, 2, 10, 8);
        public TaskCompletionSource<PixelRect?>? Pending;
        public int Selections;
        public readonly List<(byte[] Png, string? File)> Copies = [];
        public readonly List<(string Text, bool Error)> Notes = [];
        public string Temp = "";
        public readonly List<string> Order = [];

        public Task<Shot?> CaptureAsync()
        {
            Order.Add("grab");
            if (Refuse) return Task.FromResult<Shot?>(null);
            var bitmap = new SKBitmap(100, 80);
            bitmap.Erase(SKColors.White);
            bitmap.SetPixel(1, 2, SKColors.Black);
            ShotPath = Path.Combine(Temp, "shot.png");
            File.WriteAllBytes(ShotPath, PngExporter.Encode(bitmap));
            return Task.FromResult<Shot?>(new Shot(bitmap, ShotPath));
        }

        public Task<PixelRect?> Select(string path)
        {
            Selections++;
            return Pending?.Task ?? Task.FromResult(Selection);
        }

        public Task<bool> SetCaptureAsync(byte[] png, string? filePath)
        {
            Copies.Add((png, filePath));
            return Task.FromResult(!ClipboardFails);
        }

        public void Show(string text, bool isError) => Notes.Add((text, isError));
        public Task HideAsync()
        {
            Order.Add("hide");
            return Task.CompletedTask;
        }
    }

    private readonly string temp = Directory.CreateTempSubdirectory("spruce-flow-").FullName;
    private readonly Fake fake = new();
    private readonly PathLayout layout;
    private readonly SettingsStore settings;
    private readonly CaptureFlow flow;

    public CaptureFlowTests()
    {
        fake.Temp = temp;
        layout = new PathLayout(temp);
        settings = new SettingsStore(layout);
        flow = new CaptureFlow(layout, new SharedSettings(settings), fake, fake.Select, fake, fake);
    }

    public void Dispose() => Directory.Delete(temp, recursive: true);

    private string[] Saved() =>
        Directory.Exists(layout.WorkspaceDir("Standard")) ? Directory.GetFiles(layout.WorkspaceDir("Standard"), "*.png") : [];

    private static (int, int) Size(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        return (bitmap.Width, bitmap.Height);
    }

    [Fact]
    public async Task Bereich_WirdGespeichert_Kopiert_UndGemerkt()
    {
        Assert.True(await flow.RunAsync(CaptureSource.Region));

        var file = Assert.Single(Saved());
        using (var bitmap = SKBitmap.Decode(file))
        {
            Assert.Equal((10, 8), (bitmap.Width, bitmap.Height));
            Assert.Equal(SKColors.Black, bitmap.GetPixel(0, 0));
        }
        Assert.Equal(file, Assert.Single(fake.Copies).File);
        Assert.Equal(new PixelRect(1, 2, 10, 8), settings.Load().LastRegion);
        Assert.Equal(("Aufnahme kopiert", false), Assert.Single(fake.Notes));
        Assert.False(File.Exists(fake.ShotPath));
    }

    [Fact]
    public async Task Abbruch_HinterlaesstNichts()
    {
        fake.Selection = null;

        Assert.False(await flow.RunAsync(CaptureSource.Region));

        Assert.Empty(Saved());
        Assert.Empty(fake.Copies);
        Assert.Empty(fake.Notes);
        Assert.False(File.Exists(fake.ShotPath));
    }

    [Fact]
    public async Task AbgelehnteAufnahme_MeldetFehlschlag()
    {
        fake.Refuse = true;

        Assert.False(await flow.RunAsync(CaptureSource.Region));

        Assert.Equal(("Aufnahme fehlgeschlagen – Details in spruce.log", true), Assert.Single(fake.Notes));
    }

    [Fact]
    public async Task SpeichernScheitert_TrotzdemKopiert()
    {
        Directory.CreateDirectory(layout.DataRoot);
        File.WriteAllText(layout.WorkspacesRoot, "eine Datei, wo ein Ordner sein müsste");

        Assert.True(await flow.RunAsync(CaptureSource.FullScreen));

        Assert.Null(Assert.Single(fake.Copies).File);
        Assert.Equal(("Nicht gespeichert, aber kopiert – Details in spruce.log", true), Assert.Single(fake.Notes));
    }

    [Fact]
    public async Task ZwischenablageScheitert_BildIstGespeichert()
    {
        fake.ClipboardFails = true;

        Assert.True(await flow.RunAsync(CaptureSource.Region));

        Assert.Single(Saved());
        Assert.Equal(("Aufnahme gespeichert – Zwischenablage nicht verfügbar", true), Assert.Single(fake.Notes));
    }

    [Fact]
    public async Task Vollbild_NimmtDieGanzeAufnahme_OhneAuswahl()
    {
        Assert.True(await flow.RunAsync(CaptureSource.FullScreen));

        Assert.Equal((100, 80), Size(Assert.Single(fake.Copies).Png));
        Assert.Equal(0, fake.Selections);
        Assert.Null(settings.Load().LastRegion);
    }

    [Fact]
    public async Task ZweiterLaufWaehrendDesErsten_WirdIgnoriert()
    {
        fake.Pending = new TaskCompletionSource<PixelRect?>();
        var first = flow.RunAsync(CaptureSource.Region);

        Assert.False(await flow.RunAsync(CaptureSource.Region));

        fake.Pending.SetResult(new PixelRect(0, 0, 5, 5));
        Assert.True(await first);
        Assert.Equal(1, fake.Selections);
    }

    [Fact]
    public async Task Verzoegert_ZaehltHerunter_UndBlendetDenHinweisErstKurzVorDerAufnahmeAus()
    {
        var delayed = new CaptureFlow(layout, new SharedSettings(settings), fake, fake.Select, fake, fake,
            seconds => fake.Order.Add("noch " + seconds));

        Assert.True(await delayed.RunAsync(CaptureSource.FullScreen, delaySeconds: 2));

        Assert.Equal(["noch 2", "noch 1", "noch ", "hide", "grab"], fake.Order);
    }

    [Fact]
    public async Task HelferScheitert_MeldetFehlschlag()
    {
        var broken = new CaptureFlow(layout, new SharedSettings(settings), fake,
            _ => throw new IOException("kein XWayland"), fake, fake);

        Assert.False(await broken.RunAsync(CaptureSource.Region));

        Assert.Equal(("Aufnahme fehlgeschlagen – Details in spruce.log", true), Assert.Single(fake.Notes));
    }

    [Theory]
    [InlineData(90, 70, 40, 40, 10, 10, 0)] // hangs over the edge: cut
    [InlineData(500, 500, 40, 40, 10, 8, 1)] // another monitor layout: ask again
    public async Task LetzterBereich_WirdBeschnitten_OderNeuGefragt(int x, int y, int w, int h, int width, int height, int asked)
    {
        settings.Save(new AppSettings { LastRegion = new PixelRect(x, y, w, h) });

        Assert.True(await flow.RunAsync(CaptureSource.LastRegion));

        Assert.Equal((width, height), Size(Assert.Single(fake.Copies).Png));
        Assert.Equal(asked, fake.Selections);
    }

    [Theory]
    [InlineData(100, 80, 0)] // same screen layout as when it was chosen
    [InlineData(160, 80, 1)] // docked or undocked since then: the numbers would point somewhere else
    public async Task LetzterBereich_GiltNurFuerDieselbeBildschirmanordnung(int width, int height, int asked)
    {
        settings.Save(new AppSettings { LastRegion = new PixelRect(5, 5, 20, 20), LastRegionPicture = new PixelRect(0, 0, width, height) });

        Assert.True(await flow.RunAsync(CaptureSource.LastRegion));

        Assert.Equal(asked, fake.Selections);
    }

    private sealed class FakeAnswer(bool works) : IClipboardTarget
    {
        public Task<bool> SetCaptureAsync(byte[] png, string? filePath) => Task.FromResult(works);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // the editor does not need the clipboard; its status line says so
    public async Task MitEditor_OeffnetIhnStattDesHinweises(bool clipboardWorks)
    {
        var opened = new List<(string Workspace, string Id, string? Note)>();
        var target = new FakeAnswer(clipboardWorks);
        var editing = new CaptureFlow(layout, new SharedSettings(settings), fake, fake.Select, target, fake,
            openEditor: (workspace, id, note) => opened.Add((workspace, id, note)));

        Assert.True(await editing.RunAsync(CaptureSource.FullScreen, withEditor: true));

        var editor = Assert.Single(opened);
        Assert.True(File.Exists(layout.ImagePath(editor.Workspace, editor.Id)));
        Assert.Equal(clipboardWorks, editor.Note is null);
        Assert.Empty(fake.Notes);
    }

    [Fact]
    public async Task Einstellungen_HabenEinenBesitzer()
    {
        var shared = new SharedSettings(settings);
        var owner = new CaptureFlow(layout, shared, fake, fake.Select, fake, fake);
        shared.Current.DefaultStrokeWidth = 11; // as the editor will, before anything was written

        Assert.True(await owner.RunAsync(CaptureSource.Region));

        Assert.Equal(11, settings.Load().DefaultStrokeWidth);
        Assert.Equal(new PixelRect(0, 0, 100, 80), settings.Load().LastRegionPicture);
    }
}
