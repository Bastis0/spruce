using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using Spruce.Linux.Capture;
using Spruce.Linux.Editor;
using Spruce.Linux.Editor.Tools;

namespace Spruce.Linux.Tests;

/// <summary>What differs from the Windows view model: the preview type, command states and the asynchronous clipboard.</summary>
public sealed class EditorViewModelTests : IDisposable
{
    private sealed class FakeClipboard(Task<bool> answer) : IClipboardTarget
    {
        public List<string?> Files { get; } = [];

        public Task<bool> SetCaptureAsync(byte[] png, string? filePath)
        {
            Files.Add(filePath);
            return answer;
        }
    }

    private readonly string root = TempDirectory.NewPath("spruce-vm");
    private readonly PathLayout layout;
    private readonly WorkspaceStore store;
    private readonly string id;

    public EditorViewModelTests()
    {
        layout = new PathLayout(root);
        store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        using var original = new SKBitmap(40, 30);
        id = store.Add(original, DateTimeOffset.Now);
    }

    public void Dispose() => TempDirectory.Delete(root);

    private EditorViewModel Load(IClipboardTarget? clipboard = null)
    {
        return EditorViewModel.Load(layout, WorkspaceRegistry.DefaultWorkspace, id,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()), clipboard);
    }

    [Fact]
    public void NachDemOeffnen_IstDasBildGezeichnet_UndKeineMeldung()
    {
        using var vm = Load();

        Assert.Equal((40, 30), (vm.ImageWidth, vm.ImageHeight));
        Assert.Equal(40, vm.PreviewImage!.Width);
        Assert.Equal("", vm.StatusMessage);
    }

    [Fact]
    public void WerkzeugUndAuswahl_LassenDieKnoepfeNeuFragen()
    {
        using var vm = Load();
        var asked = 0;
        vm.SetDashCommand.CanExecuteChanged += (_, _) => asked++;

        vm.ActiveTool = vm.Tools.First(t => t.Id == "line");
        Assert.True(asked > 0);

        var before = asked;
        vm.Mutate(d => d.Objects.Add(new RectObject { Id = "r", Bounds = new Spruce.Core.Geometry.Rect(1, 1, 10, 10) }));
        vm.Select(["r"]);
        Assert.True(asked > before);
    }

    [Fact]
    public async Task SpeichernUnter_ZweitesF12_WaehrendDerDialogOffenIst_TutNichts()
    {
        using var vm = Load();
        var answer = new TaskCompletionSource<string?>();
        var asked = 0;
        vm.RequestSavePath = _ => { asked++; return answer.Task; };

        var first = vm.SaveAsAsync();
        await vm.SaveAsAsync();
        answer.SetResult(null);
        await first;

        Assert.Equal(1, asked);
    }

    [Fact]
    public void ErgaenzteEndung_UeberschreibtNichtUngefragt()
    {
        using var vm = Load();
        var folder = Path.Combine(root, "export");
        Directory.CreateDirectory(folder);
        var existing = Path.Combine(folder, "bild.png");
        File.WriteAllText(existing, "alt");

        Assert.False(vm.ExportTo(Path.Combine(folder, "bild"))); // the dialog only asked about "bild"

        Assert.Equal("alt", File.ReadAllText(existing));
    }

    [Fact]
    public void WertAusserhalbDesReglers_BleibtStehen_WennDerReglerIhnNurZurueckmeldet()
    {
        using var vm = Load();
        var effects = vm.Document.Effects;
        effects.BorderWidth = 60;
        effects.CornerRadius = 200;
        effects.Margin = 500;
        effects.Watermark = new WatermarkSettings { Text = "x", FontSize = 200, Opacity = 2 };
        var panel = vm.EffectsPanel;

        // a slider reports its own limit back as soon as it shows such a value
        panel.BorderWidth = EffectsPanelViewModel.MaxBorderWidth;
        panel.CornerRadius = EffectsPanelViewModel.MaxCornerRadius;
        panel.Margin = EffectsPanelViewModel.MaxMargin;
        panel.WatermarkFontSize = EffectsPanelViewModel.MaxWatermarkFontSize;
        panel.WatermarkOpacity = EffectsPanelViewModel.MaxWatermarkOpacityPercent;

        Assert.False(vm.IsDirty);
        Assert.Equal((60, 200, 500, 200, 2.0), (effects.BorderWidth, effects.CornerRadius, effects.Margin, effects.Watermark.FontSize, effects.Watermark.Opacity));

        panel.BorderWidth = 7; // the user's own choice still counts
        Assert.Equal(7, vm.Document.Effects.BorderWidth);
    }

    [Fact]
    public void EndeEinerGeste_WirdGemeldet()
    {
        using var vm = Load();
        var changes = new List<bool>();
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(EditorViewModel.IsGestureActive)) changes.Add(vm.IsGestureActive); };

        vm.BeginGesture();
        vm.EndGesture();
        vm.BeginGesture();
        vm.CancelGesture();

        Assert.Equal([true, false, true, false], changes);
    }

    [Fact]
    public void JpegGewaehlt_OhneEndung_SchreibtEineJpgDatei()
    {
        using var vm = Load();
        var folder = Path.Combine(root, "export-jpg");
        Directory.CreateDirectory(folder);

        Assert.True(vm.ExportTo(Path.Combine(folder, "bild"), jpegChosen: true));

        var written = File.ReadAllBytes(Path.Combine(folder, "bild.jpg"));
        Assert.Equal((byte)0xFF, written[0]);
        Assert.False(vm.ExportTo(Path.Combine(folder, "bild"), jpegChosen: true)); // the dialog never asked about bild.jpg
    }

    [Fact]
    public async Task Kopieren_OhneZwischenablage_SagtEs()
    {
        using var vm = Load(new FakeClipboard(Task.FromResult(false)));

        await vm.CopyToClipboardAsync();

        Assert.Equal("Die Zwischenablage ist gerade nicht verfügbar.", vm.StatusMessage);
    }

    [Fact]
    public async Task Uebernehmen_SchliesstSofort_UndMeldetEineGescheiterteZwischenablage()
    {
        var answer = new TaskCompletionSource<bool>();
        var clipboard = new FakeClipboard(answer.Task);
        using var vm = Load(clipboard);
        vm.Mutate(d => d.Objects.Add(new RectObject { Id = "r", Bounds = new Spruce.Core.Geometry.Rect(1, 1, 10, 10) }));
        var closed = false;
        vm.CloseRequested += () => closed = true;
        string? note = null;
        var previous = EditorLauncher.Notify;
        EditorLauncher.Notify = text => note = text;
        try
        {
            var committing = vm.CommitAsync();

            Assert.True(closed); // before the clipboard answered
            Assert.False(vm.IsDirty);
            Assert.Equal(layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, id), Assert.Single(clipboard.Files));
            answer.SetResult(false);
            await committing;
            Assert.Equal("Bild gespeichert – Zwischenablage nicht verfügbar", note);
        }
        finally
        {
            EditorLauncher.Notify = previous;
        }
    }

    [Fact]
    public async Task SchliessenWaehrendKopiertWird_IstHarmlos()
    {
        var answer = new TaskCompletionSource<bool>();
        var vm = Load(new FakeClipboard(answer.Task));
        var copying = vm.CopyToClipboardAsync();

        vm.Dispose();
        answer.SetResult(true);

        await copying;
    }
}
