using System;
using System.IO;
using System.Linq;
using System.Windows.Input;
using SkiaSharp;
using Spruce.App.Editor;
using Spruce.App.Editor.Tools;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Tests;

public sealed class ToolRegistryTests
{
    private sealed class StubTool(string id, Key key, bool draws, string icon = "M0,0 L1,1") : ToolBase(id, id, key, Cursors.Arrow, icon)
    {
        public override bool DrawsObjects => draws;
        public override AnnotationObject? CreatePrototype(DefaultSeed seed) => null;
        public override void OnPress(EditorViewModel vm, CorePoint p) { }
        public override void OnDrag(EditorViewModel vm, CorePoint p) { }
        public override void OnRelease(EditorViewModel vm, CorePoint p) { }
    }

    [Fact]
    public void AlleVierzehnWerkzeugeSindVollstaendigRegistriert()
    {
        var tools = ToolRegistry.CreateTools();

        Assert.Equal(14, tools.Count);
        ToolRegistry.Validate(tools); // throws for a missing prototype, duplicate id/shortcut or a missing icon
        Assert.Equal(13, tools.Count(t => t.DrawsObjects));
        Assert.Equal("Pfeil (A)", tools.First(t => t.Id == "arrow").ToolTipText);
    }

    [Fact]
    public void WerkzeugOhnePrototyp_SchlaegtBeiDerValidierungFehl_NichtErstBeimKlick()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ToolRegistry.Validate([new StubTool("neu", Key.Q, draws: true)]));
        Assert.Contains("prototype", ex.Message);
    }

    [Fact]
    public void DoppelteIdDoppeltesKuerzelOderFehlendesIcon_SchlaegtFehl()
    {
        Assert.Throws<InvalidOperationException>(() => ToolRegistry.Validate([new StubTool("a", Key.Q, false), new StubTool("a", Key.W, false)]));
        Assert.Throws<InvalidOperationException>(() => ToolRegistry.Validate([new StubTool("a", Key.Q, false), new StubTool("b", Key.Q, false)]));
        Assert.Throws<InvalidOperationException>(() => ToolRegistry.Validate([new StubTool("a", Key.Q, false, icon: "")]));
    }

    [Fact]
    public void Vorgaben_KommenVonDenWerkzeugen_MitAusnahmenFuerHervorhebungStoererSchritt()
    {
        var defaults = new ToolDefaults("#2E7D52", 7, ToolRegistry.PrototypeFactories());

        Assert.False(defaults.Has("select"));
        var rect = (RectObject)defaults.CreateObject("rect");
        Assert.Equal("#2E7D52", rect.Color);
        Assert.Equal(7, rect.Width);
        Assert.Equal("#000000", ((RedactObject)defaults.CreateObject("redact")).Fill);
        Assert.Equal("#F9AB00", defaults.CreateObject("highlight").Color);
        var step = (StepObject)defaults.CreateObject("step");
        Assert.Equal("#2E7D52", step.Fill);
        Assert.Equal("#FFFFFF", step.TextColor);
        Assert.Equal(32, step.Size);
        Assert.Equal(13, ToolRegistry.PrototypeFactories().Count());
    }

    [Fact]
    public void FarbeWirdFuerWerkzeugeMitEigenerFarbeNichtGemerkt() =>
        Assert.Equal(["highlight", "redact"], ToolRegistry.ToolsWithoutColorPersistence().OrderBy(x => x));
}

public sealed class ToolBehaviourTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-apptest");
    private readonly EditorViewModel vm;

    public ToolBehaviourTests()
    {
        var layout = new PathLayout(root);
        var store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        vm = Create(store, "t", null);
    }

    private EditorViewModel Create(WorkspaceStore store, string id, string? readOnlyReason) =>
        new(WorkspaceRegistry.DefaultWorkspace, id, store, Path.Combine(root, id + ".png"), new SKBitmap(800, 500), new AnnotationDocument(), readOnlyReason,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));

    public void Dispose()
    {
        vm.Dispose();
        TempDirectory.Delete(root);
    }

    /// <summary>WPF input classes (Keyboard.Modifiers) need a single-threaded apartment.</summary>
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

    private void Use(string id) => vm.ActiveTool = vm.Tools.First(t => t.Id == id);

    private void Drag(string tool, params (double X, double Y)[] path)
    {
        Use(tool);
        var t = vm.ActiveTool;
        t.OnPress(vm, new CorePoint(path[0].X, path[0].Y));
        foreach (var (x, y) in path.Skip(1)) t.OnDrag(vm, new CorePoint(x, y));
        t.OnRelease(vm, new CorePoint(path[^1].X, path[^1].Y));
    }

    private int UndoDepth()
    {
        var depth = 0;
        while (vm.UndoCommand.CanExecute(null)) { vm.Undo(); depth++; }
        for (var i = 0; i < depth; i++) vm.Redo();
        return depth;
    }

    [Fact]
    public void Ziehen_ErzeugtGenauEinObjekt_EinUndoSchritt_UndWaehltEsAus()
    {
        OnSta(() =>
        {
            Drag("arrow", (100, 100), (150, 120), (300, 200));

            var arrow = Assert.IsType<ArrowObject>(Assert.Single(vm.Document.Objects));
            Assert.Equal(new CorePoint(300, 200), arrow.To);
            Assert.Equal(arrow.Id, vm.SelectedId);
            Assert.Equal(1, UndoDepth());
            Assert.Equal("arrow", vm.ActiveTool.Id);
        });
    }

    [Theory]
    [InlineData("arrow")]
    [InlineData("line")]
    public void ZumStartZurueckGezogenerPfeilOderLinie_ErzeugtNichts(string tool)
    {
        OnSta(() =>
        {
            Drag(tool, (100, 100), (200, 100), (100.5, 100.5));

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(0, UndoDepth());
            Assert.False(vm.IsDirty);
        });
    }

    [Theory]
    [InlineData("rect")]
    [InlineData("ellipse")]
    [InlineData("highlight")]
    [InlineData("obfuscate")]
    [InlineData("redact")]
    public void ExaktWaagerechtOderSenkrechtGezogeneBox_ErzeugtNichts(string tool)
    {
        OnSta(() =>
        {
            Drag(tool, (100, 100), (200, 100));
            Drag(tool, (100, 100), (100, 200));

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(0, UndoDepth());
        });
    }

    [Fact]
    public void LupeMitEntarteterQuelle_ErzeugtNichts()
    {
        OnSta(() =>
        {
            Drag("magnifier", (100, 100), (200, 100));

            Assert.Empty(vm.Document.Objects);
        });
    }

    [Fact]
    public void Entartetes_LaesstDieRedoHistorieIntakt()
    {
        OnSta(() =>
        {
            Drag("rect", (10, 10), (60, 60));
            vm.Undo();
            Assert.True(vm.RedoCommand.CanExecute(null));

            Drag("rect", (100, 100), (200, 100)); // degenerate: cancelled

            Assert.True(vm.RedoCommand.CanExecute(null));
        });
    }

    [Fact]
    public void KlickOhneZiehen_ErzeugtNichts()
    {
        OnSta(() =>
        {
            Use("rect");
            vm.ActiveTool.OnPress(vm, new CorePoint(50, 50));
            vm.ActiveTool.OnDrag(vm, new CorePoint(51, 51));
            vm.ActiveTool.OnRelease(vm, new CorePoint(51, 51));

            Assert.Empty(vm.Document.Objects);
        });
    }

    [Fact]
    public void FarbeAmGewaehltenPfeil_WirdVorgabeFuerDenNaechstenPfeil()
    {
        OnSta(() =>
        {
            Drag("arrow", (10, 10), (100, 100));
            vm.SelectionColor = "#D93025";

            Drag("arrow", (10, 200), (100, 300));

            Assert.Equal("#D93025", ((ArrowObject)vm.Document.Objects[1]).Color);
        });
    }

    [Fact]
    public void FarbeAmGewaehltenRechteck_BeiPfeilWerkzeug_AendertDiePfeilVorgabeNicht()
    {
        OnSta(() =>
        {
            Drag("rect", (10, 10), (100, 100));
            var rectId = vm.SelectedId!;
            Use("arrow");
            vm.Select([rectId]); // a rectangle is selected while the arrow tool is active

            vm.SelectionColor = "#D93025";

            Assert.Equal("#1F5C3A", vm.Defaults.Prototype("arrow")!.Color);
            Assert.Equal("#D93025", ((RectObject)vm.Document.Objects[0]).Color);
        });
    }

    [Fact]
    public void FarbeAmGewaehltenObjekt_MitAuswahlwerkzeug_AendertDieVorgabenNicht()
    {
        OnSta(() =>
        {
            Drag("arrow", (10, 10), (100, 100));
            vm.ActivateSelectTool();
            vm.Select([vm.Document.Objects[0].Id]);

            vm.SelectionColor = "#D93025";

            Assert.Equal("#D93025", vm.Document.Objects[0].Color);
            Assert.Equal("#1F5C3A", vm.Defaults.Prototype("arrow")!.Color);
        });
    }

    [Fact]
    public void TextBearbeitenInSchreibgeschuetztemDokument_OeffnetNichts_UndMeldetEsInDerStatuszeile()
    {
        OnSta(() =>
        {
            using var readOnly = Create(new WorkspaceStore(new PathLayout(root), WorkspaceRegistry.DefaultWorkspace), "r", "Nur Ansicht.");
            var opened = false;
            readOnly.TextEditRequested += (_, _) => opened = true;

            var handled = readOnly.RequestTextEdit("x", false);

            Assert.False(handled);
            Assert.False(opened);
            Assert.Equal("Nur Ansicht.", readOnly.StatusMessage);
        });
    }

    [Fact]
    public void BeginnenBei_SchnelleAenderungenFallenInEinenUndoSchrittZusammen()
    {
        OnSta(() =>
        {
            vm.NumberingStart = 4;
            vm.NumberingStart = 7; // e.g. wheel notches within a second

            Assert.Equal(7, vm.NumberingStart);
            vm.Undo();
            Assert.Equal(1, vm.NumberingStart);
            Assert.False(vm.UndoCommand.CanExecute(null));
        });
    }

    // ---- step order and text border (spec 6.3) ----------------------------------------------------------

    private void AddSteps(params string[] ids) =>
        vm.Mutate(d =>
        {
            foreach (var id in ids)
            {
                d.Objects.Add(new StepObject { Id = id });
                d.Objects.Add(new ArrowObject { Id = "a" + id, From = new CorePoint(0, 0), To = new CorePoint(5, 5) });
            }
        });

    private StepObject[] Steps() => vm.Document.Objects.OfType<StepObject>().ToArray();

    [Fact]
    public void SchrittGroesse_AmGriffZiehen_EinUndoSchritt_KeinNeuerSchritt_NaechsterUebernimmtSie()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));                         // places the step and leaves it selected
            Drag("step", (116, 116), (125, 120), (130, 125)); // its bottom right grip, outside the circle

            var step = Assert.Single(Steps());
            Assert.Equal(60, step.Size);
            Assert.Equal(new CorePoint(100, 100), step.At);
            Assert.Equal(60, vm.SelectionStepSize); // the slider follows
            Assert.Equal(2, UndoDepth());

            Drag("step", (300, 300));
            Assert.Equal(60, Steps()[1].Size);
        });
    }

    [Fact]
    public void SchrittGriff_WirdNurAmGewaehltenSchrittErkannt_DamitErNichtAmRasterEinrastet()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));
            Assert.True(vm.ActiveTool.GrabsGrip(vm, new CorePoint(118, 117)));
            Assert.False(vm.ActiveTool.GrabsGrip(vm, new CorePoint(100, 100)));
            Assert.False(vm.ActiveTool.GrabsGrip(vm, new CorePoint(300, 300)));

            vm.ClearSelection();
            Assert.False(vm.ActiveTool.GrabsGrip(vm, new CorePoint(118, 117)));
        });
    }

    [Fact]
    public void SchrittGroesse_EscBeimZiehen_StelltDieGroesseWiederHer()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));
            var tool = vm.ActiveTool;
            tool.OnPress(vm, new CorePoint(116, 116));
            tool.OnDrag(vm, new CorePoint(140, 140));
            Assert.Equal(80, Steps()[0].Size);
            tool.OnCancel(vm);

            Assert.Equal(32, Assert.Single(Steps()).Size);
            Assert.Equal(1, UndoDepth());
            Drag("step", (300, 300));
            Assert.Equal(32, Steps()[1].Size);
        });
    }

    [Fact]
    public void SchrittGroesse_MitDemAuswahlWerkzeug_LaesstDieVorgabeInRuhe()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));
            Drag("select", (100, 100));
            Drag("select", (116, 116), (130, 130));
            Assert.Equal(60, Steps()[0].Size);

            Drag("step", (300, 300));
            Assert.Equal(32, Steps()[1].Size);
        });
    }

    [Fact]
    public void Schritt_VerschiebenMitDemSchrittWerkzeug_AendertDieGroesseNicht()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));
            Drag("step", (102, 101), (152, 141));

            var step = Assert.Single(Steps());
            Assert.Equal(new CorePoint(150, 140), step.At);
            Assert.Equal(32, step.Size);
        });
    }

    [Fact]
    public void WeiterMit_NachDreiSchrittenMit5Fortsetzen_DerNaechsteIst6()
    {
        OnSta(() =>
        {
            foreach (var x in new[] { 100, 200, 300, 400 }) Drag("step", (x, 100));
            Assert.Equal("", vm.SelectedStepContinueAt);
            vm.SelectedStepContinueAt = "5";
            Assert.Equal(5, vm.SelectedStepNumber);
            Drag("step", (500, 100));

            Assert.Equal("", vm.SelectedStepContinueAt); // the next step just counts on
            Assert.Equal([1, 2, 3, 5, 6], StepNumbering.Assign(vm.Document).Values);
            Assert.Equal(6, UndoDepth());

            vm.Select([Steps()[3].Id]);
            vm.SelectedStepContinueAt = "";
            Assert.Equal([1, 2, 3, 4, 5], StepNumbering.Assign(vm.Document).Values);
        });
    }

    [Fact]
    public void WeiterMit_UngueltigeOderGleicheEingabe_AendertNichts()
    {
        OnSta(() =>
        {
            Drag("step", (100, 100));
            vm.SelectedStepContinueAt = "abc";
            vm.SelectedStepContinueAt = " ";
            Assert.Equal(1, UndoDepth());
            vm.Select([Steps()[0].Id]); // undoing the placing above dropped the selection
            vm.SelectedStepContinueAt = "5000";
            Assert.Equal("999", vm.SelectedStepContinueAt);
        });
    }

    [Fact]
    public void WeiterMit_DuplizierenLoeschenUndEbenen()
    {
        OnSta(() =>
        {
            foreach (var x in new[] { 100, 200, 300 }) Drag("step", (x, 100));
            vm.Select([Steps()[1].Id]);
            vm.SelectedStepContinueAt = "5"; // 1, 5, 6
            vm.DuplicateSelection();
            Assert.Equal([1, 5, 6, 7], StepNumbering.Assign(vm.Document).Values); // the copy counts on instead of being a second 5

            vm.Select([Steps()[1].Id]);
            vm.BringToFrontCommand.Execute(null);
            Assert.Equal([1, 5, 6, 7], StepNumbering.Assign(vm.Document).Values);

            vm.Select([Steps()[1].Id]);
            vm.DeleteSelection();
            Assert.Equal([1, 5, 6], StepNumbering.Assign(vm.Document).Values);
        });
    }

    private string[] StepIds() => vm.Document.Objects.OfType<StepObject>().Select(s => s.Id).ToArray();

    [Fact]
    public void SchrittFrueherUndSpaeter_JeEinUndoSchritt_AnDenEndenGesperrt()
    {
        OnSta(() =>
        {
            AddSteps("s1", "s2", "s3");
            vm.ActivateSelectTool();
            vm.Select(["s2"]);
            Assert.True(vm.ShowStepOrder);
            Assert.Equal(2, vm.SelectedStepNumber);

            vm.StepEarlierCommand.Execute(null);
            Assert.Equal(["s2", "s1", "s3"], StepIds());
            Assert.Equal(1, vm.SelectedStepNumber);
            Assert.False(vm.StepEarlierCommand.CanExecute(null));
            Assert.True(vm.StepLaterCommand.CanExecute(null));
            Assert.Equal("as1", vm.Document.Objects[1].Id); // the arrows stay where they are

            vm.Undo();
            Assert.Equal(["s1", "s2", "s3"], StepIds());
            Assert.Equal(1, UndoDepth()); // only the adding
        });
    }

    [Fact]
    public void NummerEintippen_VerschiebtDenSchritt_BegrenztUndMitStartwert()
    {
        OnSta(() =>
        {
            AddSteps("s1", "s2", "s3");
            vm.NumberingStart = 10;
            vm.ActivateSelectTool();
            vm.Select(["s1"]);
            Assert.Equal(10, vm.SelectedStepNumber);

            vm.SelectedStepNumber = 99; // clamped to the last place
            Assert.Equal(["s2", "s3", "s1"], StepIds());
            Assert.Equal(12, vm.SelectedStepNumber);
            var depth = UndoDepth();
            vm.SelectedStepNumber = 12; // same place: no undo step
            Assert.Equal(depth, UndoDepth());
        });
    }

    [Fact]
    public void NummerUndReihenfolge_NurBeiGenauEinemSchritt()
    {
        OnSta(() =>
        {
            AddSteps("s1", "s2");
            vm.ActivateSelectTool();
            vm.Select(["s1", "s2"]);
            Assert.False(vm.ShowStepOrder);
            vm.Select(["as1"]);
            Assert.False(vm.ShowStepOrder);
            Assert.False(vm.StepLaterCommand.CanExecute(null));
        });
    }

    [Fact]
    public void TextRahmen_AmObjektUndAlsWerkzeugvorgabe_KeinErlaubt()
    {
        OnSta(() =>
        {
            Use("text");
            Assert.True(vm.ShowBorder);
            Assert.Null(vm.SelectionBorder);
            vm.SelectionBorder = "#1a73e8"; // nothing selected: the text tool's default
            Assert.Equal("#1A73E8", ((TextObject)vm.Defaults.Prototype("text")!).BorderColor);

            var text = (TextObject)vm.CreateObject("text");
            text.Bounds = new Spruce.Core.Geometry.Rect(10, 10, 100, 30);
            vm.Mutate(d => d.Objects.Add(text));
            Assert.Equal("#1A73E8", text.BorderColor);
            vm.Select([text.Id]);
            vm.SelectionBorder = null; // "kein"
            Assert.Null(((TextObject)vm.Document.Objects[0]).BorderColor);
            Assert.Null(((TextObject)vm.Defaults.Prototype("text")!).BorderColor); // the text tool is active: its default follows

            Use("rect");
            Assert.False(vm.ShowBorder);
        });
    }

    // ---- polygon: corners by click, driven the way CanvasView drives tool and mode ------------------------

    /// <summary>A click: the first one goes to the tool (which starts the mode), later ones to the running mode.</summary>
    private void Click(double x, double y)
    {
        var p = new CorePoint(x, y);
        if (vm.CanvasMode is { } mode)
        {
            mode.OnPress(p);
            mode.OnRelease(p);
        }
        else
        {
            vm.ActiveTool.OnPress(vm, p);
            vm.ActiveTool.OnRelease(vm, p);
        }
    }

    private void DoubleClick(double x, double y) => vm.CanvasMode?.OnDoubleClick(new CorePoint(x, y));

    private bool PressKey(Key key) => vm.CanvasMode?.OnKeyDown(key, ModifierKeys.None) ?? false;

    [Fact]
    public void Polygon_DreiKlicksUndDoppelklick_ErzeugenEinGeschlossenesObjektMitDreiPunkten_EinUndoSchritt()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100);
            Click(300, 100);
            Click(200, 250);
            DoubleClick(200, 250);

            var polygon = Assert.IsType<FreehandObject>(Assert.Single(vm.Document.Objects));
            Assert.True(polygon.Closed);
            Assert.Equal([new CorePoint(100, 100), new CorePoint(300, 100), new CorePoint(200, 250)], polygon.Points);
            Assert.Equal(polygon.Id, vm.SelectedId);
            Assert.Equal("polygon", vm.ActiveTool.Id);
            Assert.Null(vm.CanvasMode);
            Assert.Equal(1, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_EnterSchliesst_UndDasWerkzeugBleibtFuerDasNaechsteAktiv()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(10, 10); Click(90, 10); Click(50, 80); Click(10, 60);
            Assert.True(PressKey(Key.Enter));
            Click(200, 200); Click(300, 200); Click(250, 300);
            Assert.True(PressKey(Key.Enter));

            Assert.Equal([4, 3], vm.Document.Objects.Cast<FreehandObject>().Select(o => o.Points.Count));
            Assert.Equal(2, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_KlickAufDieErsteEcke_SchliesstUndErgaenztKeineDuplikatEcke()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250);
            Click(104, 103); // within 8 screen px (zoom 1) of the first corner

            var polygon = Assert.IsType<FreehandObject>(Assert.Single(vm.Document.Objects));
            Assert.Equal(3, polygon.Points.Count);
            Assert.True(polygon.Closed);
            Assert.Null(vm.CanvasMode);
            Assert.Equal(1, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_KlickNebenDerErstenEcke_SchliesstNicht()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250);
            Click(120, 100); // 20 px away: a fourth corner

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(4, ((PolygonMode)vm.CanvasMode!).Corners.Count);
        });
    }

    [Fact]
    public void Polygon_Esc_VerwirftAllesOhneUndoSchritt()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250);
            Assert.True(PressKey(Key.Escape));

            Assert.Empty(vm.Document.Objects);
            Assert.Null(vm.CanvasMode);
            Assert.Equal(0, UndoDepth());
            Assert.False(vm.IsDirty);
            Assert.Equal("polygon", vm.ActiveTool.Id);
        });
    }

    [Fact]
    public void Polygon_ZweiEckenUndEnter_ErzeugenNichts_DasPolygonBleibtInArbeit()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100);
            PressKey(Key.Enter);

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(2, ((PolygonMode)vm.CanvasMode!).Corners.Count); // not thrown away
            Assert.Equal(PolygonMode.TooFewCornersMessage, vm.StatusMessage);
            Assert.Equal(0, UndoDepth());
            Assert.False(vm.IsDirty);

            Click(200, 250);
            PressKey(Key.Enter);
            Assert.Equal(3, ((FreehandObject)Assert.Single(vm.Document.Objects)).Points.Count);
        });
    }

    [Fact]
    public void Polygon_DoppelklickMitZweiEcken_ErzeugtNichts_DasPolygonBleibtInArbeit()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100);
            Click(300, 100);
            DoubleClick(300, 100);

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(2, ((PolygonMode)vm.CanvasMode!).Corners.Count);
            Assert.Equal(0, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_DoppelklickAufDieErsteEcke_SchliesstEinmal_UndBeginntKeinNeues()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250);
            Click(100, 100); // first press of the double-click: closes
            Click(100, 100); // second press reaches the tool again (no mode any more)

            Assert.Single(vm.Document.Objects);
            Assert.Null(vm.CanvasMode);
            Assert.Equal(1, UndoDepth());

            Click(100, 100); // a later, separate click starts the next polygon as usual
            Assert.NotNull(vm.CanvasMode);
        });
    }

    [Fact]
    public void Polygon_SpeichernSchliesstEsZuerst()
    {
        OnSta(() =>
        {
            Spruce.Core.Imaging.PngExporter.Write(new SKBitmap(800, 500), new PathLayout(root).ImagePath(WorkspaceRegistry.DefaultWorkspace, "t"));
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250);

            Assert.True(vm.Save());

            Assert.True(((FreehandObject)Assert.Single(vm.Document.Objects)).Closed);
            Assert.Null(vm.CanvasMode);
            Assert.False(vm.IsDirty);
        });
    }

    [Fact]
    public void Polygon_SpeichernMitZweiEcken_SpeichertNicht_UndBehaeltDasPolygon()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100);

            Assert.False(vm.Save());

            Assert.Empty(vm.Document.Objects);
            Assert.Equal(2, ((PolygonMode)vm.CanvasMode!).Corners.Count);
            Assert.Equal(PolygonMode.TooFewCornersMessage, vm.StatusMessage);
        });
    }

    [Fact]
    public void Polygon_Rueckschritt_EntferntDieLetzteEcke_UndDieLetzteBeendetDenModus()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(300, 100); Click(200, 250); Click(50, 250);
            PressKey(Key.Back);

            var mode = (PolygonMode)vm.CanvasMode!;
            Assert.Equal([new CorePoint(100, 100), new CorePoint(300, 100), new CorePoint(200, 250)], mode.Corners);
            PressKey(Key.Enter);
            Assert.Equal(3, ((FreehandObject)Assert.Single(vm.Document.Objects)).Points.Count);

            Click(10, 10);
            PressKey(Key.Back);
            Assert.Null(vm.CanvasMode);
            Assert.Single(vm.Document.Objects);
            Assert.Equal(1, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_ZweimalAnDerselbenStelleUndWerkzeugwechsel_LassenKeinenHalbenZustandZurueck()
    {
        OnSta(() =>
        {
            Use("polygon");
            Click(100, 100); Click(100.5, 100.5); // the same spot twice is one corner
            Assert.Single(((PolygonMode)vm.CanvasMode!).Corners);

            Use("rect"); // another tool abandons the polygon in progress
            Assert.Null(vm.CanvasMode);
            Assert.Empty(vm.Document.Objects);
            Assert.Equal(0, UndoDepth());
        });
    }

    [Fact]
    public void Polygon_Vorgaben_FolgenDerEigenschaftenLeiste_UndGeschlossenBleibt()
    {
        OnSta(() =>
        {
            Use("polygon");
            vm.SelectionColor = "#D93025"; // nothing selected: edits the tool's remembered colour
            Click(100, 100); Click(300, 100); Click(200, 250);
            PressKey(Key.Enter);

            var polygon = (FreehandObject)Assert.Single(vm.Document.Objects);
            Assert.Equal("#D93025", polygon.Color);
            Assert.True(polygon.Closed);
            Assert.True(((FreehandObject)vm.Defaults.Prototype("freehand")!).Closed == false);
        });
    }

    [Fact]
    public void Polygon_InSchreibgeschuetztemDokument_StartetNichts()
    {
        OnSta(() =>
        {
            using var readOnly = Create(new WorkspaceStore(new PathLayout(root), WorkspaceRegistry.DefaultWorkspace), "ro", "Nur Ansicht.");
            readOnly.ActiveTool = readOnly.Tools.First(t => t.Id == "polygon");
            readOnly.ActiveTool.OnPress(readOnly, new CorePoint(10, 10));

            Assert.Null(readOnly.CanvasMode);
            Assert.Equal("Nur Ansicht.", readOnly.StatusMessage);
        });
    }
}
