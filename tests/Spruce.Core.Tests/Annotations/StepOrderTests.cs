using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Annotations;

public class StepOrderTests
{
    /// <summary>Steps s1..s3 with an arrow between s1 and s2 and a rectangle after s3, numbering from <paramref name="start"/>.</summary>
    private static AnnotationDocument Doc(int start = 1) => new()
    {
        NumberingStart = start,
        Objects =
        {
            new StepObject { Id = "s1" },
            new ArrowObject { Id = "a", From = new Point(0, 0), To = new Point(9, 9) },
            new StepObject { Id = "s2" },
            new StepObject { Id = "s3" },
            new RectObject { Id = "r" },
        },
    };

    private static string[] Ids(AnnotationDocument d) => d.Objects.Select(o => o.Id).ToArray();

    [Fact]
    public void Frueher_TauschtMitDemVorigenSchritt_AndereObjekteBleibenStehen()
    {
        var doc = Doc();
        Assert.True(StepOrder.Move(doc, "s2", -1));
        Assert.Equal(["s2", "a", "s1", "s3", "r"], Ids(doc));
        Assert.Equal(1, StepNumbering.Assign(doc)["s2"]);
        Assert.Equal(2, StepNumbering.Assign(doc)["s1"]);
    }

    [Fact]
    public void Spaeter_TauschtMitDemNaechstenSchritt()
    {
        var doc = Doc();
        Assert.True(StepOrder.Move(doc, "s1", +1));
        Assert.Equal(["s2", "a", "s1", "s3", "r"], Ids(doc));
    }

    [Fact]
    public void AmAnfangOderEnde_PassiertNichts()
    {
        var doc = Doc();
        Assert.False(StepOrder.Move(doc, "s1", -1));
        Assert.False(StepOrder.Move(doc, "s3", +1));
        Assert.False(StepOrder.Move(doc, "a", -1)); // not a step
        Assert.False(StepOrder.Move(doc, "fehlt", +1));
        Assert.Equal(["s1", "a", "s2", "s3", "r"], Ids(doc));
    }

    [Fact]
    public void AufNummer_MitStartwertUngleichEins()
    {
        var doc = Doc(start: 5); // numbers 5, 6, 7
        Assert.Equal(7, StepOrder.NumberOf(doc, "s3"));
        Assert.True(StepOrder.MoveToNumber(doc, "s3", 5));
        Assert.Equal(["s3", "a", "s1", "s2", "r"], Ids(doc));
        var n = StepNumbering.Assign(doc);
        Assert.Equal([5, 6, 7], new[] { n["s3"], n["s1"], n["s2"] });
    }

    [Fact]
    public void AufNummer_WirdBegrenzt_UndGleicheNummerAendertNichts()
    {
        var doc = Doc(start: 5);
        Assert.True(StepOrder.MoveToNumber(doc, "s1", 99));
        Assert.Equal(["s2", "a", "s3", "s1", "r"], Ids(doc));
        Assert.True(StepOrder.MoveToNumber(doc, "s1", -3));
        Assert.Equal(["s1", "a", "s2", "s3", "r"], Ids(doc));
        Assert.False(StepOrder.MoveToNumber(doc, "s1", 5));
        Assert.Null(StepOrder.NumberOf(doc, "a"));
    }
}

public class TextBorderPropertyTests
{
    [Fact]
    public void TextHatRahmen_AndereTypenNicht()
    {
        Assert.True(ObjectProperties.SupportsBorder(new TextObject()));
        Assert.False(ObjectProperties.SupportsBorder(new RectObject()));
        Assert.False(ObjectProperties.SupportsBorder(new CalloutObject()));
    }

    [Fact]
    public void Rahmenfarbe_LesenSetzenUndKein()
    {
        var text = new TextObject();
        Assert.Null(ObjectProperties.GetBorder(text));
        ObjectProperties.SetBorder(text, "#1C1F1D");
        Assert.Equal("#1C1F1D", text.BorderColor);
        Assert.Equal("#1C1F1D", ObjectProperties.GetBorder(text));
        ObjectProperties.SetBorder(text, null);
        Assert.Null(text.BorderColor);
    }

    [Fact]
    public void Werkzeugvorgabe_MerktSichDenRahmen()
    {
        var defaults = new ToolDefaults("#1F5C3A", 4, [new("text", _ => new TextObject())]);
        defaults.Edit("text", o => ObjectProperties.SetBorder(o, "#1A73E8"));
        Assert.Equal("#1A73E8", ((TextObject)defaults.CreateObject("text")).BorderColor);
    }
}
