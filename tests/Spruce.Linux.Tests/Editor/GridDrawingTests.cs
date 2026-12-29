using Avalonia.Input;
using System;
using System.IO;
using System.Linq;
using SkiaSharp;
using Spruce.Linux.Editor;
using Spruce.Linux.Editor.Tools;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.Linux.Tests;

/// <summary>
/// The drawing aids of the editor: Ctrl axis lock, Shift 15 degree steps, the grid and snapping to it. EditorInput.Modifiers
/// cannot be set in a test, so the modifier state is faked per thread (<see cref="EditorInput.Fake"/>), and the step the
/// canvas does between mouse and tool (<see cref="GridOptions.PointForTool"/>) is called the way CanvasView calls it.
/// </summary>
public sealed class GridDrawingTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-gridtest");
    private readonly EditorViewModel vm;
    private readonly PathLayout layout;

    public GridDrawingTests()
    {
        layout = new PathLayout(root);
        var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        vm = new EditorViewModel(WorkspaceRegistry.DefaultWorkspace, "t", store, Path.Combine(root, "t.png"), new SKBitmap(800, 500), new AnnotationDocument(), null,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));
    }

    public void Dispose()
    {
        vm.Dispose();
        TempDirectory.Delete(root);
    }

    private static void OnSta(Action body) => body();

    private void Use(string id) => vm.ActiveTool = vm.Tools.First(t => t.Id == id);

    /// <summary>What the canvas hands to the active drawing tool for a raw image point.</summary>
    private CorePoint Fed(double x, double y) => vm.Grid.PointForTool(new CorePoint(x, y), vm.ActiveTool.DrawsObjects, EditorInput.Modifiers);

    private void Drag(string tool, params (double X, double Y)[] path)
    {
        Use(tool);
        var t = vm.ActiveTool;
        t.OnPress(vm, Fed(path[0].X, path[0].Y));
        foreach (var (x, y) in path.Skip(1)) t.OnDrag(vm, Fed(x, y));
        t.OnRelease(vm, Fed(path[^1].X, path[^1].Y));
    }

    private int UndoDepth()
    {
        var depth = 0;
        while (vm.UndoCommand.CanExecute(null)) { vm.Undo(); depth++; }
        for (var i = 0; i < depth; i++) vm.Redo();
        return depth;
    }

    // ---- Ctrl axis lock ---------------------------------------------------------------------------------

    [Theory]
    [InlineData("arrow")]
    [InlineData("line")]
    public void MitStrg_WirdDieLinieWaagerecht(string tool)
    {
        OnSta(() =>
        {
            using (EditorInput.Fake(KeyModifiers.Control)) Drag(tool, (100, 100), (200, 110), (300, 130));

            var (from, to) = Ends(Assert.Single(vm.Document.Objects));
            Assert.Equal(new CorePoint(100, 100), from);
            Assert.Equal(new CorePoint(300, 100), to);
            Assert.Equal(1, UndoDepth());
        });
    }

    [Theory]
    [InlineData("arrow")]
    [InlineData("line")]
    public void MitStrg_WirdDieLinieSenkrecht_WennDieSenkrechteNaeherIst(string tool)
    {
        OnSta(() =>
        {
            using (EditorInput.Fake(KeyModifiers.Control)) Drag(tool, (100, 100), (120, 250), (130, 300));

            var (_, to) = Ends(Assert.Single(vm.Document.Objects));
            Assert.Equal(new CorePoint(100, 300), to);
        });
    }

    [Fact]
    public void StrgGewinntVorUmschalt_UndUmschaltAlleinRastetAuf15Grad()
    {
        OnSta(() =>
        {
            using (EditorInput.Fake(KeyModifiers.Control | KeyModifiers.Shift)) Drag("line", (100, 100), (300, 140));
            Assert.Equal(new CorePoint(300, 100), Ends(Assert.Single(vm.Document.Objects)).To);

            using (EditorInput.Fake(KeyModifiers.Shift)) Drag("line", (100, 200), (300, 240));
            var shifted = Ends(vm.Document.Objects[1]).To;
            Assert.NotEqual(200, shifted.Y, 3); // not axis locked: 11.3 degrees became 15
            Assert.Equal(Math.Tan(15 * Math.PI / 180), (shifted.Y - 200) / (shifted.X - 100), 6);
        });
    }

    [Fact]
    public void OhneModifikator_BleibtDieLinieFrei()
    {
        OnSta(() =>
        {
            Drag("line", (100, 100), (300, 140));

            Assert.Equal(new CorePoint(300, 140), Ends(Assert.Single(vm.Document.Objects)).To);
        });
    }

    [Fact]
    public void Polygon_MitStrg_LiegtDasNaechsteSegmentWaagerechtOderSenkrecht()
    {
        OnSta(() =>
        {
            Use("polygon");
            vm.ActiveTool.OnPress(vm, Fed(100, 100));
            var mode = (PolygonMode)vm.CanvasMode!;

            using (EditorInput.Fake(KeyModifiers.Control))
            {
                mode.OnPress(Fed(300, 120));   // closer to horizontal
                mode.OnPress(Fed(310, 400));   // closer to vertical, from (300,100)
            }

            Assert.Equal([new CorePoint(100, 100), new CorePoint(300, 100), new CorePoint(300, 400)], mode.Corners);
        });
    }

    // ---- snap to grid -----------------------------------------------------------------------------------

    [Fact]
    public void Einrasten_Aus_LiefertDenPunktUnveraendert()
    {
        OnSta(() =>
        {
            Use("line");

            Assert.Equal(new CorePoint(113.4, 57.2), Fed(113.4, 57.2));
        });
    }

    [Fact]
    public void EineLinieMitEinrasten_LandetAufRasterpunkten_UndIstEinUndoSchritt()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            vm.Grid.Spacing = 20;

            Drag("line", (103, 58), (150, 70), (237, 141));

            var (from, to) = Ends(Assert.Single(vm.Document.Objects));
            Assert.Equal(new CorePoint(100, 60), from);
            Assert.Equal(new CorePoint(240, 140), to);
            Assert.Equal(1, UndoDepth());
        });
    }

    [Fact]
    public void Einrasten_FolgtDemGeaendertenAbstand()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            vm.Grid.Spacing = 50;
            Use("arrow");

            Assert.Equal(new CorePoint(150, 50), Fed(137, 31));

            vm.Grid.Spacing = 5;
            Assert.Equal(new CorePoint(135, 30), Fed(137, 31));
        });
    }

    [Fact]
    public void Alt_SetztDasEinrastenAus()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            Use("line");

            using (EditorInput.Fake(KeyModifiers.Alt)) Assert.Equal(new CorePoint(103, 58), Fed(103, 58));

            Assert.Equal(new CorePoint(100, 60), Fed(103, 58)); // the next point snaps again
        });
    }

    [Fact]
    public void DerZeigerDerAuswahl_KommtUngerastetAn_DasWerkzeugRastetSelbst()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            Use("select");

            Assert.Equal(new CorePoint(103, 58), Fed(103, 58));
        });
    }

    [Fact]
    public void BeimVerschiebenMitDerAuswahl_RastetDieEckeEin()
    {
        OnSta(() =>
        {
            Drag("rect", (100, 100), (200, 180));
            vm.Grid.Snap = true;

            Use("select");
            vm.ActiveTool.OnPress(vm, Fed(100, 120)); // on the left edge (not on a handle): an unfilled box is hit on its outline
            vm.ActiveTool.OnDrag(vm, Fed(113, 133));
            vm.ActiveTool.OnRelease(vm, Fed(113, 133));

            var bounds = ((RectObject)vm.Document.Objects[0]).Bounds;
            Assert.Equal(120, bounds.X); // 113 by the pointer, the next line of the grid is at 120
            Assert.Equal(120, bounds.Y);
        });
    }

    [Fact]
    public void StrgNachDemEinrasten_RichtetVomEingerastetenStartpunktAus()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;

            using (EditorInput.Fake(KeyModifiers.Control)) Drag("line", (103, 58), (237, 71));

            var (from, to) = Ends(Assert.Single(vm.Document.Objects));
            Assert.Equal(new CorePoint(100, 60), from);
            Assert.Equal(new CorePoint(240, 60), to); // snapped to (240, 80), then locked to the start's horizontal
        });
    }

    [Fact]
    public void Polygon_EckenRastenEin_NurDerPolygonModus_NichtDerZuschnitt()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            Use("polygon");
            vm.ActiveTool.OnPress(vm, Fed(103, 58));
            var mode = (PolygonMode)vm.CanvasMode!;

            mode.OnPress(vm.Grid.PointForTool(new CorePoint(297, 63), mode.SnapsToGrid, EditorInput.Modifiers));

            Assert.Equal([new CorePoint(100, 60), new CorePoint(300, 60)], mode.Corners);
            mode.Cancel();
            vm.BeginCrop();
            Assert.False(vm.CanvasMode!.SnapsToGrid);
        });
    }

    [Fact]
    public void NurDieAuswahlZeichnetNicht() =>
        Assert.Equal(["select"], ToolRegistry.CreateTools().Where(t => !t.DrawsObjects).Select(t => t.Id));

    [Fact]
    public void FreihandUndMarkerRastenNie_DieUebrigenFormWerkzeugeSchon()
    {
        var tools = ToolRegistry.CreateTools();

        Assert.Equal(["freehand", "highlight", "select"], tools.Where(t => !t.SnapsToGrid).Select(t => t.Id).OrderBy(x => x));
        Assert.Equal(11, tools.Count(t => t.SnapsToGrid)); // arrow, line, rect, ellipse, polygon, step, text, callout, obfuscate, redact, magnifier
    }

    [Fact]
    public void FreihandMitEinrasten_BleibtEinFreierStrich()
    {
        OnSta(() =>
        {
            vm.Grid.Snap = true;
            Use("freehand");

            Assert.Equal(new CorePoint(103, 58), vm.Grid.PointForTool(new CorePoint(103, 58), vm.ActiveTool.SnapsToGrid, EditorInput.Modifiers));
        });
    }

    // ---- the grid is never part of an image -------------------------------------------------------------

    [Fact]
    public void NachDemLoesenDerAnsicht_HaeltKeinGeteiltesObjektSieMehrFest()
    {
        var weak = AttachedAndDetached();

        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(weak.IsAlive, "a detached CanvasView is still referenced (event subscription left behind)");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference AttachedAndDetached()
    {
        var view = new CanvasView();
        view.Attach(vm, new Avalonia.Controls.ScrollViewer());
        view.Detach();
        // the render queued by Attach holds the view until the dispatcher has run it
        Avalonia.Threading.Dispatcher.CurrentDispatcher.RunJobs();
        return new WeakReference(view);
    }

    [Fact]
    public void DasRasterGehoertNieInsGespeicherteBild()
    {
        OnSta(() =>
        {
            using (var blank = new SKBitmap(800, 500)) Spruce.Core.Imaging.PngExporter.Write(blank, layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, "t"));
            vm.Grid.Visible = true;
            vm.Grid.Spacing = 20;
            vm.Grid.OpacityPercent = 100;
            Drag("line", (400, 400), (500, 400));

            Assert.True(vm.Save());

            using var saved = SKBitmap.Decode(layout.ImagePath(WorkspaceRegistry.DefaultWorkspace, "t"));
            // the picture is transparent; a burned-in grid line (100 % grey) would show on the lines at multiples of 20
            Assert.Equal(0, saved.GetPixel(20, 10).Alpha);
            Assert.Equal(0, saved.GetPixel(100, 200).Alpha);
            Assert.Equal(0, saved.GetPixel(21, 10).Alpha);
        });
    }

    private static (CorePoint From, CorePoint To) Ends(AnnotationObject o) => o switch
    {
        LineObject l => (l.From, l.To),
        ArrowObject a => (a.From, a.To),
        _ => throw new InvalidOperationException(o.GetType().Name),
    };

    // ---- moving and resizing snap too (Linux; asked for on 2026-12-29) -----------------------------------

    private void DragSelection(double fromX, double fromY, double toX, double toY, KeyModifiers held = KeyModifiers.None)
    {
        var select = vm.Tools.First(t => t.Id == EditorViewModel.SelectToolId);
        using (EditorInput.Fake(held))
        {
            select.OnPress(vm, new CorePoint(fromX, fromY));
            select.OnDrag(vm, new CorePoint(toX, toY));
            select.OnRelease(vm, new CorePoint(toX, toY));
        }
    }

    private T Added<T>(T obj) where T : AnnotationObject
    {
        vm.Mutate(d => d.Objects.Add(obj));
        vm.Select([obj.Id]);
        return obj;
    }

    private static Spruce.Core.Geometry.Rect Box(double x, double y, double w, double h) => new(x, y, w, h);

    [Fact]
    public void Verschieben_SetztDieEckeAufsRaster_DieGroesseBleibt()
    {
        vm.Grid.Snap = true;
        var rect = Added(new RectObject { Id = "r", Bounds = Box(103, 107, 90, 50) });

        DragSelection(125, 107, 162, 130);

        Assert.Equal(Box(140, 140, 90, 50), rect.Bounds); // 140/130 would be where the pointer alone takes it
    }

    [Theory]
    [InlineData(false, KeyModifiers.None)]
    [InlineData(true, KeyModifiers.Alt)]
    public void Verschieben_OhneRasten_FolgtDerMausGenau(bool snap, KeyModifiers held)
    {
        vm.Grid.Snap = snap;
        var rect = Added(new RectObject { Id = "r", Bounds = Box(103, 107, 90, 50) });

        DragSelection(125, 107, 162, 130, held);

        Assert.Equal(Box(140, 130, 90, 50), rect.Bounds);
    }

    [Fact]
    public void Verschieben_MehrererObjekte_BehaeltDieAbstaende()
    {
        vm.Grid.Snap = true;
        var rect = Added(new RectObject { Id = "r", Bounds = Box(103, 107, 90, 50) });
        var other = Added(new RectObject { Id = "s", Bounds = Box(311, 213, 40, 40) });
        vm.Select(["r", "s"]);

        DragSelection(125, 107, 162, 130);

        Assert.Equal(Box(140, 140, 90, 50), rect.Bounds);
        Assert.Equal(Box(348, 246, 40, 40), other.Bounds);
    }

    [Fact]
    public void Verschieben_EinerSchrittnummer_SetztDieMitteAufsRaster()
    {
        vm.Grid.Snap = true;
        var step = Added(new StepObject { Id = "n", At = new CorePoint(103, 107), Size = 32 });

        DragSelection(103, 107, 151, 138);

        Assert.Equal(new CorePoint(160, 140), step.At);
    }

    [Fact]
    public void GroesseAendern_SetztDieGezogeneEckeAufsRaster()
    {
        vm.Grid.Snap = true;
        var rect = Added(new RectObject { Id = "r", Bounds = Box(100, 100, 90, 50) });

        DragSelection(190, 150, 233, 188); // the lower right corner

        Assert.Equal(Box(100, 100, 140, 80), rect.Bounds);
    }
}

public sealed class GridOptionsTests
{
    [Fact]
    public void Werte_GehenInDieEinstellungen_UndWerdenBegrenzt()
    {
        var settings = new AppSettings();
        var grid = new GridOptions(settings, () => { })
        {
            Visible = true,
            Snap = true,
            Spacing = 1000,
            OpacityPercent = 1,
        };

        Assert.True(settings.EditorGridVisible);
        Assert.True(settings.EditorGridSnap);
        Assert.Equal(100, settings.EditorGridSpacing);
        Assert.Equal(10, settings.EditorGridOpacityPercent);
        Assert.Equal(100, grid.Spacing);
    }

    [Fact]
    public void Aenderungen_MeldenSichUeberPropertyChanged_NurWennSichWasAendert()
    {
        var grid = new GridOptions(new AppSettings(), () => { });
        var names = new System.Collections.Generic.List<string?>();
        grid.PropertyChanged += (_, e) => names.Add(e.PropertyName);

        grid.Visible = true;
        grid.Visible = true;
        grid.Spacing = 20; // the default already
        grid.Spacing = 35;
        grid.OpacityPercent = 80;

        Assert.Equal(["Visible", "Spacing", "OpacityPercent"], names);
    }

    [Fact]
    public void Speichern_GehtGebuendeltUndNurBeiAenderung()
    {
        var saves = 0;
        var grid = new GridOptions(new AppSettings(), () => saves++);

        grid.Flush();
        Assert.Equal(0, saves);

        grid.Spacing = 30;
        grid.Spacing = 31;
        grid.OpacityPercent = 50;
        Assert.Equal(0, saves); // debounced: nothing yet
        grid.Flush();
        Assert.Equal(1, saves);
        grid.Flush();
        Assert.Equal(1, saves);
    }

    [Fact]
    public void EinSpeicherfehler_WirftNicht()
    {
        var grid = new GridOptions(new AppSettings(), () => throw new IOException("voll")) { Visible = true };

        grid.Flush();
    }

    [Fact]
    public void DasselbeEinstellungsObjekt_GibtDieselbeInstanz_EinAnderes_EineNeue()
    {
        var settings = new AppSettings();
        var first = GridOptions.Get(settings, () => { });

        Assert.Same(first, GridOptions.Get(settings, () => { }));
        Assert.NotSame(first, GridOptions.Get(new AppSettings(), () => { }));
    }

    [Fact]
    public void StrgR_SchaltetDasRasterUm_UndKollidiertMitNichts()
    {
        Assert.Equal(EditorCommand.ToggleGrid, EditorShortcuts.Find(KeyModifiers.Control, Key.R));
        Assert.Null(EditorShortcuts.Find(KeyModifiers.None, Key.R)); // plain R stays the rectangle tool
        Assert.Equal(EditorShortcuts.All.Count, EditorShortcuts.All.Select(s => (s.Modifiers, s.Key)).Distinct().Count());
    }
}
