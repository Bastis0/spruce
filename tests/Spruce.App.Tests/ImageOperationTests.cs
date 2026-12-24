using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using SkiaSharp;
using Spruce.App.Editor;
using Spruce.App.Editor.Tools;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using CorePoint = Spruce.Core.Geometry.Point;
using CoreRect = Spruce.Core.Geometry.Rect;

namespace Spruce.App.Tests;

/// <summary>Crop, image effects, colour picker and "Speichern unter" of the editor, without any window.</summary>
public sealed class ImageOperationTests : IDisposable
{
    private static readonly SKColor Green = new(0x1F, 0x5C, 0x3A);

    private readonly string root = TempDirectory.NewPath("spruce-imgops");
    private readonly EditorViewModel vm;
    private readonly PathLayout layout;

    public ImageOperationTests()
    {
        var layout = new PathLayout(root);
        var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        var source = new SKBitmap(800, 500);
        source.Erase(Green);
        vm = new EditorViewModel(WorkspaceRegistry.DefaultWorkspace, "t", store, Path.Combine(root, "t.png"), source, new AnnotationDocument(), null,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories())) { Layout = layout };
        this.layout = layout;
    }

    public void Dispose()
    {
        vm.Dispose();
        TempDirectory.Delete(root);
    }

    /// <summary>The crop frame reads Keyboard.Modifiers, which needs a single-threaded apartment.</summary>
    private static void OnSta(Action body)
    {
        Exception? failure = null;
        var thread = new System.Threading.Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private int UndoDepth()
    {
        var depth = 0;
        while (vm.UndoCommand.CanExecute(null)) { vm.Undo(); depth++; }
        for (var i = 0; i < depth; i++) vm.Redo();
        return depth;
    }

    private void AddRect(double x, double y) =>
        vm.Mutate(d => d.Objects.Add(new RectObject { Id = "r" + d.Objects.Count, Bounds = new CoreRect(x, y, 50, 40) }));

    private static void Drag(ICanvasMode mode, CorePoint from, CorePoint to)
    {
        mode.OnPress(from);
        mode.OnMove(to);
        mode.OnRelease(to);
    }

    // ---- crop -------------------------------------------------------------------------------------------

    [Fact]
    public void Zuschnitt_StartetMitDemGanzenBild_UndBestaetigenIstEinUndoSchritt_ObjekteWandernMit()
    {
        OnSta(() =>
        {
            AddRect(100, 100);
            var before = UndoDepth();
            var crop = new CropMode();
            crop.Begin(vm);
            Assert.Equal(new CropRect(0, 0, 800, 500), crop.Frame);
            Assert.True(vm.IsCropping);

            Drag(crop, new CorePoint(0, 0), new CorePoint(50, 40)); // the top-left handle

            Assert.Equal(new CropRect(50, 40, 750, 460), crop.Frame);
            Assert.Single(vm.Document.Objects);
            Assert.Equal(default, vm.Document.Crop); // dragging the frame changes nothing yet
            crop.Confirm();

            Assert.False(vm.IsCropping);
            Assert.Equal(new CropRect(50, 40, 750, 460), vm.Document.Crop);
            Assert.Equal(new CoreRect(50, 60, 50, 40), ((RectObject)vm.Document.Objects[0]).Bounds);
            Assert.Equal(before + 1, UndoDepth());
            vm.RefreshPreview();
            Assert.Equal((750, 460), (vm.ImageWidth, vm.ImageHeight));

            vm.Undo();
            Assert.Equal(new CoreRect(100, 100, 50, 40), ((RectObject)vm.Document.Objects[0]).Bounds);
            Assert.Equal(default, vm.Document.Crop);
        });
    }

    [Fact]
    public void ZweiterZuschnitt_RechnetInOriginalkoordinaten_UndZuruecksetzenIstEinSchritt()
    {
        OnSta(() =>
        {
            AddRect(300, 300);
            var first = new CropMode();
            first.Begin(vm);
            Drag(first, new CorePoint(0, 0), new CorePoint(100, 100));
            first.Confirm();
            vm.RefreshPreview();
            var second = new CropMode();
            second.Begin(vm);
            Drag(second, new CorePoint(0, 0), new CorePoint(50, 50));
            second.Confirm();

            Assert.Equal(new CropRect(150, 150, 650, 350), vm.Document.Crop);
            Assert.Equal(new CoreRect(150, 150, 50, 40), ((RectObject)vm.Document.Objects[0]).Bounds);
            Assert.True(vm.CanResetCrop);
            var depth = UndoDepth();

            vm.ResetCrop();

            Assert.Equal(new CropRect(0, 0, 800, 500), vm.Document.Crop);
            Assert.Equal(new CoreRect(300, 300, 50, 40), ((RectObject)vm.Document.Objects[0]).Bounds);
            Assert.False(vm.CanResetCrop);
            Assert.Equal(depth + 1, UndoDepth());
        });
    }

    [Fact]
    public void ZuschnittAbbrechen_UndGanzesBildBestaetigen_HinterlassenNichts()
    {
        OnSta(() =>
        {
            var cancelled = new CropMode();
            cancelled.Begin(vm);
            Drag(cancelled, new CorePoint(800, 500), new CorePoint(400, 250));
            Assert.True(cancelled.OnKeyDown(Key.Escape, ModifierKeys.None));
            Assert.Null(vm.CanvasMode);

            var whole = new CropMode();
            whole.Begin(vm);
            whole.Confirm();

            Assert.Equal(0, UndoDepth());
            Assert.False(vm.IsDirty);
            Assert.Equal(default, vm.Document.Crop);
        });
    }

    [Fact]
    public void Zuschnittrahmen_VerschiebenPfeiltastenUndKlickDanebenBleibenImBild()
    {
        OnSta(() =>
        {
            var crop = new CropMode();
            crop.Begin(vm);
            Drag(crop, new CorePoint(800, 500), new CorePoint(500, 300)); // the bottom-right handle: now 500 x 300 at (0,0)
            Assert.Equal(new CropRect(0, 0, 500, 300), crop.Frame);

            Drag(crop, new CorePoint(200, 100), new CorePoint(260, 130)); // inside: move by (60, 30)
            Assert.Equal(new CropRect(60, 30, 500, 300), crop.Frame);

            crop.OnKeyDown(Key.Right, ModifierKeys.Shift);
            crop.OnKeyDown(Key.Down, ModifierKeys.None);
            Assert.Equal(new CropRect(70, 31, 500, 300), crop.Frame);

            for (var i = 0; i < 40; i++) crop.OnKeyDown(Key.Right, ModifierKeys.Shift); // never out of the picture
            Assert.Equal(new CropRect(300, 31, 500, 300), crop.Frame);

            crop.OnPress(new CorePoint(10, 10)); // outside the frame, released without moving: the frame stays
            crop.OnRelease(new CorePoint(10, 10));
            Assert.Equal(new CropRect(300, 31, 500, 300), crop.Frame);
        });
    }

    [Fact]
    public void NeuerRahmenDurchZiehenAusserhalb_UndEnterBestaetigt()
    {
        OnSta(() =>
        {
            var crop = new CropMode();
            crop.Begin(vm);
            Drag(crop, new CorePoint(800, 500), new CorePoint(400, 250)); // 400 x 250 at (0,0)
            Drag(crop, new CorePoint(600, 400), new CorePoint(500, 320)); // outside: a new frame from (600,400) back to (500,320)
            Assert.Equal(new CropRect(500, 320, 100, 80), crop.Frame);

            Assert.True(crop.OnKeyDown(Key.Enter, ModifierKeys.None));

            Assert.Equal(new CropRect(500, 320, 100, 80), vm.Document.Crop);
            Assert.Null(vm.CanvasMode);
        });
    }

    [Fact]
    public void RueckgaengigWaehrendDesZuschnitts_BeendetDenModus()
    {
        OnSta(() =>
        {
            AddRect(10, 10);
            new CropMode().Begin(vm);

            vm.Undo();

            Assert.Null(vm.CanvasMode);
            Assert.Empty(vm.Document.Objects);
        });
    }

    // ---- effects ----------------------------------------------------------------------------------------

    [Fact]
    public void Effekte_SliderZiehenIstEinUndoSchritt_ZweiEigenschaftenSindZwei()
    {
        var panel = vm.EffectsPanel;

        panel.CornerRadius = 4;
        panel.CornerRadius = 8;
        panel.CornerRadius = 12;
        Assert.Equal(12, vm.Document.Effects.CornerRadius);
        Assert.Equal(1, UndoDepth());

        panel.Margin = 10;
        panel.Margin = 20;
        Assert.Equal(2, UndoDepth());

        vm.Undo();
        Assert.Equal(0, vm.Document.Effects.Margin);
        Assert.Equal(12, vm.Document.Effects.CornerRadius);
        Assert.Equal(0, panel.Margin); // the panel shows the restored value
    }

    [Fact]
    public void Effekte_GleicherWertOderEcho_HinterlaesstKeinenSchritt()
    {
        var panel = vm.EffectsPanel;

        panel.CornerRadius = 0;
        panel.BorderStyle = BorderStyle.None;
        panel.WatermarkText = "";
        panel.ResizeWidthText = "";

        Assert.Equal(0, UndoDepth());
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void Effekte_WerteLandenImDokument_WasserzeichenLeerHeisstKeines()
    {
        var panel = vm.EffectsPanel;

        panel.BorderStyle = BorderStyle.Shadowed;
        panel.BorderColor = "#1f5c3a";
        panel.Margin = 16;
        panel.WatermarkText = "Entwurf";
        panel.ResizeWidthText = "400";
        panel.RotateRightCommand.Execute(null);
        panel.FlipHorizontal = true;

        var fx = vm.Document.Effects;
        Assert.Equal(BorderStyle.Shadowed, fx.Border);
        Assert.Equal("#1F5C3A", fx.BorderColor);
        Assert.Equal(16, fx.Margin);
        Assert.Equal("Entwurf", fx.Watermark!.Text);
        Assert.Equal(400, fx.ResizeWidth);
        Assert.Equal(90, fx.RotateDegrees);
        Assert.True(fx.FlipHorizontal);
        Assert.Equal("Ergebnis: 400 × 250 px", panel.ResizeResultText);

        panel.RotateLeftCommand.Execute(null);
        panel.RotateLeftCommand.Execute(null);
        Assert.Equal(270, fx.RotateDegrees); // 90 - 180, wrapped
        panel.ResizeWidthText = "";
        Assert.Null(fx.ResizeWidth);
        Assert.Equal("Original: 800 × 500 px", panel.ResizeResultText);
    }

    [Fact]
    public void EffekteZuruecksetzen_IstEinSchritt_UndNurWennWasZuTunIst()
    {
        var panel = vm.EffectsPanel;
        Assert.False(panel.ResetCommand.CanExecute(null));

        panel.BorderStyle = BorderStyle.Torn;
        panel.CornerRadius = 20;
        panel.WatermarkText = "x";
        var depth = UndoDepth();
        Assert.True(panel.ResetCommand.CanExecute(null));

        panel.ResetCommand.Execute(null);

        Assert.True(vm.Document.Effects.IsDefault);
        Assert.Equal(depth + 1, UndoDepth());
        vm.Undo();
        Assert.Equal(BorderStyle.Torn, vm.Document.Effects.Border);
        Assert.Equal(20, vm.Document.Effects.CornerRadius);
    }

    [Fact]
    public async Task Effekte_VorschauWirdNachDemEntprellenGerendert_UndAlteRendersVerfallen()
    {
        var panel = vm.EffectsPanel;
        panel.IsOpen = true;
        panel.Margin = 10;
        panel.Margin = 20;
        panel.CornerRadius = 12;

        await panel.PreviewIdle;

        Assert.NotNull(panel.PreviewImage);
        Assert.Equal("", panel.PreviewStatus);
        // 800 x 500 plus a margin of 20 on each side, scaled down to the preview width of 640
        Assert.Equal(PixelsFor(840), panel.PreviewImage!.PixelWidth);
    }

    private static int PixelsFor(int width) => Math.Min(width, EffectsPanelViewModel.PreviewMaxWidth);

    [Fact]
    public async Task Dispose_WaehrendEinRenderLaeuft_BlockiertNicht_RendertAufEigenerKopie_UndVeroeffentlichtNichts()
    {
        var panel = vm.EffectsPanel;
        using var entered = new System.Threading.ManualResetEventSlim();
        using var release = new System.Threading.ManualResetEventSlim();
        panel.RenderGate = () =>
        {
            entered.Set();
            release.Wait();
        };
        panel.IsOpen = true;
        Assert.True(entered.Wait(10000)); // the render is in progress and held

        var watch = System.Diagnostics.Stopwatch.StartNew();
        vm.Dispose(); // frees the editor's source bitmap at once: no waiting for the render
        Assert.True(watch.ElapsedMilliseconds < 2000, $"Dispose blocked for {watch.ElapsedMilliseconds} ms");
        Assert.False(panel.SourceCopyFreed); // the running render still owns its copy

        release.Set();
        await panel.PreviewIdle;

        Assert.Null(panel.PreviewImage); // nothing was published after the dispose
        Assert.True(panel.SourceCopyFreed); // the last job freed the copy
    }

    [Fact]
    public void Wasserzeichen_TextLoeschen_EntferntDasWasserzeichen()
    {
        var panel = vm.EffectsPanel;
        panel.WatermarkText = "Entwurf";
        panel.WatermarkOpacity = 80;
        Assert.NotNull(vm.Document.Effects.Watermark);

        panel.WatermarkText = "";

        Assert.Null(vm.Document.Effects.Watermark);
        Assert.True(vm.Document.Effects.IsDefault);
        Assert.False(panel.ResetCommand.CanExecute(null));
    }

    // ---- colour picker on the canvas ----------------------------------------------------------------------

    [Fact]
    public void Pipette_LiestDieFarbeDerLeinwand_UndBeendetDenModus()
    {
        string? picked = null;

        vm.BeginEyedropper(hex => picked = hex);
        Assert.IsType<EyedropperMode>(vm.CanvasMode);
        vm.CanvasMode!.OnRelease(new CorePoint(10.7, 20.2));

        Assert.Equal("#1F5C3A", picked);
        Assert.Null(vm.CanvasMode);
        Assert.Equal(0, UndoDepth());
    }

    [Fact]
    public void Pipette_KlickAusserhalbDesBildes_WirdIgnoriert_EscBeendet()
    {
        OnSta(() =>
        {
            string? picked = null;
            vm.BeginEyedropper(hex => picked = hex);

            vm.CanvasMode!.OnRelease(new CorePoint(-5, 10));
            vm.CanvasMode!.OnRelease(new CorePoint(900, 10));

            Assert.Null(picked);
            Assert.NotNull(vm.CanvasMode);
            Assert.True(vm.CanvasMode!.OnKeyDown(Key.Escape, ModifierKeys.None));
            Assert.Null(vm.CanvasMode);
            Assert.Null(picked);
        });
    }

    [Fact]
    public void ToolbarPipette_SetztDieFarbeDesAktuellenWerkzeugs()
    {
        OnSta(() =>
        {
            vm.ActiveTool = vm.Tools.First(t => t.Id == "arrow");
            vm.Defaults.Edit("arrow", o => o.Color = "#FFFFFF");
            Assert.Equal("#FFFFFF", vm.SelectionColor);

            vm.PickColorCommand.Execute(null);
            vm.CanvasMode!.OnRelease(new CorePoint(100, 100));

            Assert.Equal("#1F5C3A", vm.SelectionColor);
        });
    }

    // ---- Speichern unter ----------------------------------------------------------------------------------

    [Fact]
    public void SpeichernUnter_SchreibtPngMitEffekten_OhneDenZustandZuAendern()
    {
        vm.EffectsPanel.Margin = 10; // also an unsaved change
        var path = Path.Combine(root, "export", "bild.png");
        Assert.True(vm.IsDirty);

        Assert.True(vm.ExportTo(path));

        using var decoded = SKBitmap.Decode(path);
        Assert.Equal((820, 520), (decoded.Width, decoded.Height)); // annotations + margin effect
        Assert.True(vm.IsDirty); // the workspace capture is untouched, nothing was marked saved
        Assert.False(File.Exists(Path.Combine(root, "t.png")));
        Assert.StartsWith("Gespeichert unter", vm.StatusMessage);
    }

    [Fact]
    public void SpeichernUnter_JpegEndung_SchreibtEinJpeg()
    {
        var path = Path.Combine(root, "export", "bild.jpg");

        Assert.True(vm.ExportTo(path));

        var bytes = File.ReadAllBytes(path);
        Assert.Equal((0xFF, 0xD8), (bytes[0], bytes[1]));
    }

    [Fact]
    public void SpeichernUnter_Fehler_LandenInDerStatuszeile()
    {
        Directory.CreateDirectory(root);
        var blocked = Path.Combine(root, "blocked");
        File.WriteAllText(blocked, "keine Ordner"); // a file where the folder should be

        Assert.False(vm.ExportTo(Path.Combine(blocked, "bild.png")));

        Assert.StartsWith("Speichern fehlgeschlagen", vm.StatusMessage);
    }

    [Fact]
    public void SpeichernUnter_FragtDenPfadAb_AbbrechenSchreibtNichts()
    {
        var asked = "";
        vm.RequestSavePath = name => { asked = name; return null; };

        vm.SaveAs();

        Assert.Equal("t", asked);
        Assert.False(vm.IsDirty);
    }

    [Fact]
    public void SpeichernUnter_FremdeEndung_BekommtPng_UndDieStatuszeileSagtEs()
    {
        var path = Path.Combine(root, "export", "bild.txt");

        Assert.True(vm.ExportTo(path));

        Assert.False(File.Exists(path));
        using var decoded = SKBitmap.Decode(path + ".png");
        Assert.NotNull(decoded);
        Assert.Contains("Endung .png ergänzt", vm.StatusMessage);
    }

    [Fact]
    public void SpeichernUnter_EigeneDateienVonSpruce_WerdenAbgelehnt()
    {
        foreach (var target in new[]
        {
            layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, "t"), layout.OriginalPath(WorkspaceRegistry.DefaultWorkspace, "t"),
            layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, "t"), layout.ThumbPath(WorkspaceRegistry.DefaultWorkspace, "t"),
            Path.Combine(layout.WorkspaceDir("Anderer"), ".spruce", "x.png"),
        })
        {
            Assert.False(vm.ExportTo(target));
            Assert.Equal("Dieser Ort gehört zu Spruce – bitte einen anderen wählen", vm.StatusMessage);
            Assert.False(File.Exists(target));
        }
    }

    [Fact]
    public void ErneutesWaehlenDesAktivenWerkzeugs_BeendetDenModus()
    {
        OnSta(() =>
        {
            new CropMode().Begin(vm);

            vm.ActiveTool = vm.ActiveTool;

            Assert.Null(vm.CanvasMode);
        });
    }
}
