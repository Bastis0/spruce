using Spruce.Core.Annotations;
using Spruce.Core.Editing;

namespace Spruce.Core.Tests.Editing;

public class ToolDefaultsTests
{
    [Fact]
    public void NeuesObjekt_UebernimmtDieGemerktenEigenschaftenDesWerkzeugs()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        defaults.Edit("arrow", o =>
        {
            o.Color = "#D93025";
            o.Width = 9;
            o.Dash = DashStyle.Dashed;
            o.Shadow = true;
            ((ArrowObject)o).EndHead = ArrowHead.Open;
            ((ArrowObject)o).Curved = true;
        });

        var arrow = Assert.IsType<ArrowObject>(defaults.CreateObject("arrow"));

        Assert.Equal("#D93025", arrow.Color);
        Assert.Equal(9, arrow.Width);
        Assert.Equal(DashStyle.Dashed, arrow.Dash);
        Assert.True(arrow.Shadow);
        Assert.Equal(ArrowHead.Open, arrow.EndHead);
        Assert.True(arrow.Curved);
    }

    [Fact]
    public void JedesWerkzeugErzeugtSeinenObjekttyp_MitFrischerId()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var expected = new Dictionary<string, Type>
        {
            ["arrow"] = typeof(ArrowObject), ["line"] = typeof(LineObject), ["rect"] = typeof(RectObject),
            ["ellipse"] = typeof(EllipseObject), ["freehand"] = typeof(FreehandObject), ["step"] = typeof(StepObject),
            ["text"] = typeof(TextObject), ["callout"] = typeof(CalloutObject), ["highlight"] = typeof(HighlightObject),
            ["obfuscate"] = typeof(ObfuscateObject), ["redact"] = typeof(RedactObject), ["magnifier"] = typeof(MagnifierObject),
        };

        foreach (var (id, type) in expected)
        {
            var a = defaults.CreateObject(id);
            var b = defaults.CreateObject(id);
            Assert.IsType(type, a);
            Assert.NotEqual(a.Id, b.Id);
        }
        Assert.False(defaults.Has("select"));
    }

    [Fact]
    public void AenderungOhneAuswahl_AktualisiertNurDieVorgabenDesWerkzeugs()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);

        defaults.Edit("rect", o => o.Color = "#1A73E8");

        Assert.Equal("#1A73E8", defaults.CreateObject("rect").Color);
        Assert.Equal("#1F5C3A", defaults.CreateObject("ellipse").Color);
        Assert.Equal("#1F5C3A", defaults.CreateObject("arrow").Color);
    }

    [Fact]
    public void AenderungAmErzeugtenObjekt_AendertDieVorgabenNicht_WennNichtUeberEditFromSelection()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var placed = (FreehandObject)defaults.CreateObject("freehand");

        placed.Color = "#D93025";
        placed.Width = 20;
        placed.Points.Add(new Spruce.Core.Geometry.Point(1, 1));

        var next = (FreehandObject)defaults.CreateObject("freehand");
        Assert.Equal("#1F5C3A", next.Color);
        Assert.Equal(4, next.Width);
        Assert.Empty(next.Points);
    }

    [Fact]
    public void AenderungAmGewaehltenObjektDesWerkzeugtyps_WirdZurVorgabe()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var placed = defaults.CreateObject("arrow");
        var seen = new List<string>();
        defaults.Changed += (tool, _) => seen.Add(tool);

        defaults.EditFromSelection("arrow", [placed], o => o.Color = "#D93025");

        Assert.Equal("#D93025", defaults.CreateObject("arrow").Color);
        Assert.Equal(["arrow"], seen);
    }

    [Fact]
    public void AenderungAmGewaehltenObjektAndererArt_LaesstDieVorgabenUnberuehrt()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var rect = defaults.CreateObject("rect");
        var seen = new List<string>();
        defaults.Changed += (tool, _) => seen.Add(tool);

        defaults.EditFromSelection("arrow", [rect], o => o.Color = "#D93025");

        Assert.Equal("#1F5C3A", defaults.CreateObject("arrow").Color);
        Assert.Empty(seen);
    }

    [Fact]
    public void AenderungAmGewaehltenObjekt_MitAuswahlwerkzeug_LaesstDieVorgabenUnberuehrt()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var arrow = defaults.CreateObject("arrow");

        defaults.EditFromSelection("select", [arrow], o => o.Color = "#D93025");

        Assert.Equal("#1F5C3A", defaults.CreateObject("arrow").Color);
    }

    [Fact]
    public void GemischteAuswahl_MitEinemObjektDesWerkzeugtyps_AendertDieVorgabe()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);

        defaults.EditFromSelection("arrow", [defaults.CreateObject("rect"), defaults.CreateObject("arrow")], o => o.Width = 11);

        Assert.Equal(11, defaults.CreateObject("arrow").Width);
    }

    [Fact]
    public void WerkzeugOhneVorgabe_SchlaegtBeimAnlegenFehl_NichtErstBeimKlick()
    {
        var factories = new Dictionary<string, Func<DefaultSeed, AnnotationObject>>
        {
            ["arrow"] = seed => new ArrowObject { Color = seed.Color },
            ["broken"] = null!,
        };
        var returnsNull = new Dictionary<string, Func<DefaultSeed, AnnotationObject>> { ["x"] = _ => null! };

        Assert.Throws<ArgumentException>(() => new ToolDefaults("#1F5C3A", 4, factories));
        Assert.Throws<ArgumentException>(() => new ToolDefaults("#1F5C3A", 4, returnsNull));
    }

    [Fact]
    public void DoppelteWerkzeugId_SchlaegtFehl()
    {
        List<KeyValuePair<string, Func<DefaultSeed, AnnotationObject>>> twice =
        [
            new("arrow", _ => new ArrowObject()), new("arrow", _ => new ArrowObject()),
        ];

        Assert.Throws<ArgumentException>(() => new ToolDefaults("#1F5C3A", 4, twice));
    }

    [Fact]
    public void Edit_MeldetDieAenderungMitWerkzeug()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        var seen = new List<(string Tool, string Color)>();
        defaults.Changed += (tool, proto) => seen.Add((tool, ObjectProperties.GetColor(proto)));

        defaults.Edit("line", o => o.Color = "#8E44AD");

        Assert.Equal([("line", "#8E44AD")], seen);
    }

    [Fact]
    public void KeineVorgabenFuerAuswahl_EditWirftNicht_PrototypeIstNull()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);

        defaults.Edit("select", o => o.Color = "#000000");

        Assert.Null(defaults.Prototype("select"));
    }
}

/// <summary>The twelve prototypes the real tools declare, for tests of the UI-free logic (the tools themselves are covered by the App tests).</summary>
internal static class TestDefaults
{
    public static ToolDefaults Create(string color, double width) => new(color, width, new Dictionary<string, Func<DefaultSeed, AnnotationObject>>
    {
        ["arrow"] = s => new ArrowObject { Color = s.Color, Width = s.Width },
        ["line"] = s => new LineObject { Color = s.Color, Width = s.Width },
        ["rect"] = s => new RectObject { Color = s.Color, Width = s.Width },
        ["ellipse"] = s => new EllipseObject { Color = s.Color, Width = s.Width },
        ["freehand"] = s => new FreehandObject { Color = s.Color, Width = s.Width },
        ["step"] = s => new StepObject { Fill = s.Color },
        ["text"] = s => new TextObject { Color = s.Color },
        ["callout"] = s => new CalloutObject { Color = s.Color, Width = s.Width },
        ["highlight"] = s => new HighlightObject { Color = "#F9AB00" },
        ["obfuscate"] = _ => new ObfuscateObject(),
        ["redact"] = _ => new RedactObject(),
        ["magnifier"] = s => new MagnifierObject { Color = s.Color, Width = s.Width },
    });
}

public class ObjectPropertiesTests
{
    [Fact]
    public void SchrittFarbe_SetztFuellungUndKontrastSchrift()
    {
        var step = new StepObject();

        ObjectProperties.SetColor(step, "#F9AB00");
        Assert.Equal("#F9AB00", step.Fill);
        Assert.Equal("#000000", step.TextColor);

        ObjectProperties.SetColor(step, "#1F5C3A");
        Assert.Equal("#FFFFFF", step.TextColor);
    }

    [Fact]
    public void Faerbung_StoererUeberFuellung_AndereUeberStrichfarbe()
    {
        var redact = new RedactObject();
        var arrow = new ArrowObject();

        ObjectProperties.SetColor(redact, "#1A73E8");
        ObjectProperties.SetColor(arrow, "#1A73E8");

        Assert.Equal("#1A73E8", redact.Fill);
        Assert.Equal("#1A73E8", arrow.Color);
        Assert.Equal("#1A73E8", ObjectProperties.GetColor(redact));
        Assert.False(ObjectProperties.SupportsColor(new ObfuscateObject()));
    }

    [Fact]
    public void Faehigkeiten_KommenVonDerObjektklasse()
    {
        Assert.True(ObjectProperties.SupportsHeads(new LineObject()));
        Assert.True(ObjectProperties.SupportsCurved(new ArrowObject()));
        Assert.False(ObjectProperties.SupportsCurved(new LineObject()));
        Assert.True(ObjectProperties.SupportsCornerRadius(new RectObject()));
        Assert.False(ObjectProperties.SupportsFill(new ArrowObject()));
        Assert.True(ObjectProperties.SupportsFontFamily(new TextObject()));
        Assert.False(ObjectProperties.SupportsFontFamily(new CalloutObject()));
        Assert.True(ObjectProperties.SupportsStepSize(new StepObject()));
        Assert.False(ObjectProperties.SupportsShadow(new HighlightObject()));
        Assert.False(ObjectProperties.SupportsOpacity(new RedactObject()));
        Assert.Equal(ObjectCapability.Obfuscate, ObjectProperties.CapabilitiesOf(new ObfuscateObject()));
    }

    [Fact]
    public void JedeObjektklasseDeklariertFaehigkeiten()
    {
        var types = typeof(AnnotationObject).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(AnnotationObject)) && !t.IsAbstract);
        foreach (var type in types)
            Assert.NotNull(Attribute.GetCustomAttribute(type, typeof(CapabilitiesAttribute), false));
    }

    [Fact]
    public void Fuellung_KeineIstFuerRechteckErlaubt_NichtFuerSprechblase()
    {
        var rect = new RectObject { Fill = "#FFFFFF" };
        var callout = new CalloutObject();
        var text = new TextObject();

        ObjectProperties.SetFill(rect, null);
        ObjectProperties.SetFill(callout, null);
        ObjectProperties.SetFill(text, "#F9AB00");

        Assert.Null(rect.Fill);
        Assert.Equal("#FFFFFF", callout.Fill);
        Assert.Equal("#F9AB00", text.Background);
        Assert.Equal("#F9AB00", ObjectProperties.GetFill(text));
    }

    [Theory]
    [InlineData("#FFFFFF", "#000000")]
    [InlineData("#000000", "#FFFFFF")]
    [InlineData("#F9AB00", "#000000")]
    [InlineData("#1F5C3A", "#FFFFFF")]
    [InlineData("#D93025", "#FFFFFF")]
    public void KontrastSchrift_SchwarzAufHell_WeissAufDunkel(string fill, string expected) =>
        Assert.Equal(expected, ObjectProperties.ContrastTextColor(fill));
}
