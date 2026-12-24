using Spruce.Core.Annotations;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Annotations;

public class AnnotationJsonTests
{
    private static class TestDocuments
    {
        public static AnnotationDocument WithOneOfEveryKind() => new()
        {
            Source = "x.src.png",
            Crop = new CropRect(1, 2, 300, 200),
            NumberingStart = 3,
            Objects =
            {
                new ArrowObject { Id = "a", From = new Point(1, 2), To = new Point(3, 4), Curved = true },
                new LineObject { Id = "l", From = new Point(5, 6), To = new Point(7, 8), EndHead = ArrowHead.Open },
                new RectObject { Id = "r", Bounds = new Rect(1, 2, 3, 4), CornerRadius = 4 },
                new EllipseObject { Id = "e", Bounds = new Rect(1, 2, 3, 4), Fill = "#FFFFFF" },
                new FreehandObject { Id = "f", Points = { new Point(1, 1), new Point(2, 3) }, Closed = true },
                new StepObject { Id = "s", At = new Point(10, 10) },
                new TextObject { Id = "t", Bounds = new Rect(1, 2, 3, 4), Text = "Hallo", Background = "#EEEEEE" },
                new CalloutObject { Id = "c", Bounds = new Rect(1, 2, 3, 4), Text = "Hi", Tail = new Point(9, 9) },
                new HighlightObject { Id = "h", Bounds = new Rect(1, 2, 3, 4) },
                new ObfuscateObject { Id = "b", Bounds = new Rect(1, 2, 3, 4), Mode = ObfuscateMode.Blur, Strength = 8 },
                new RedactObject { Id = "x", Bounds = new Rect(1, 2, 3, 4) },
                new MagnifierObject { Id = "m", SourceBounds = new Rect(1, 2, 3, 4), TargetBounds = new Rect(5, 6, 7, 8), Zoom = 3 },
            },
        };
    }

    [Theory]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[\"rect\"]")]
    public void NichtTextuellerObjekttyp_WirftUnsupportedFormatException(string type)
    {
        var json = $$"""{ "format": 1, "objects": [ { "type": {{type}}, "id": "x" } ] }""";
        Assert.Throws<UnsupportedFormatException>(() => AnnotationJson.Deserialize(json));
    }

    [Fact]
    public void RoundTrip_ErhältAlleObjekttypen()
    {
        var doc = TestDocuments.WithOneOfEveryKind();
        var back = AnnotationJson.Deserialize(AnnotationJson.Serialize(doc));
        Assert.Equal(doc.Objects.Count, back.Objects.Count);
        Assert.Equal(doc.Objects.Select(o => o.GetType()), back.Objects.Select(o => o.GetType()));
    }

    [Fact]
    public void RoundTrip_ErhältFeldwerte()
    {
        var doc = TestDocuments.WithOneOfEveryKind();
        doc.Effects.Border = BorderStyle.Shadowed;
        doc.Effects.ResizeWidth = 800;
        doc.Effects.Watermark = new WatermarkSettings { Text = "Entwurf", Position = WatermarkPosition.Center };
        doc.Objects.Add(new RectObject { Id = "r2", Dash = DashStyle.Dotted, Shadow = true, Opacity = 0.5, RotationDegrees = 15 });

        var back = AnnotationJson.Deserialize(AnnotationJson.Serialize(doc));

        Assert.Equal(new CropRect(1, 2, 300, 200), back.Crop);
        Assert.Equal(3, back.NumberingStart);
        Assert.Equal(BorderStyle.Shadowed, back.Effects.Border);
        Assert.Equal(800, back.Effects.ResizeWidth);
        Assert.Equal("Entwurf", back.Effects.Watermark!.Text);
        Assert.Equal(WatermarkPosition.Center, back.Effects.Watermark.Position);
        var arrow = Assert.IsType<ArrowObject>(back.Objects[0]);
        Assert.Equal(new Point(3, 4), arrow.To);
        Assert.True(arrow.Curved);
        var free = Assert.IsType<FreehandObject>(back.Objects[4]);
        Assert.Equal(new[] { new Point(1, 1), new Point(2, 3) }, free.Points);
        var blur = Assert.IsType<ObfuscateObject>(back.Objects[9]);
        Assert.Equal(ObfuscateMode.Blur, blur.Mode);
        var rect = Assert.IsType<RectObject>(back.Objects[^1]);
        Assert.Equal(DashStyle.Dotted, rect.Dash);
        Assert.True(rect.Shadow);
        Assert.Equal(0.5, rect.Opacity);
        Assert.Equal(15, rect.RotationDegrees);
        Assert.Null(rect.Fill);
    }

    [Fact]
    public void Serialize_SchreibtTypFeldInKleinschreibung()
    {
        var json = AnnotationJson.Serialize(new AnnotationDocument
        {
            Objects = { new ArrowObject { Id = "a1", Color = "#1F5C3A" } }
        });
        Assert.Contains("\"type\": \"arrow\"", json);
    }

    [Fact]
    public void Serialize_SchreibtPunkteUndRechteckeAlsArrays()
    {
        var json = AnnotationJson.Serialize(new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 10, 20),
            Objects = { new RectObject { Bounds = new Rect(1, 2, 3, 4) } }
        });
        Assert.Contains("\"numberingStart\": 1", json);
        Assert.Contains("\"imageEffects\"", json);
        Assert.Contains("\"w\": 10", json);
        Assert.Matches(@"""bounds"": \[\s*1,\s*2,\s*3,\s*4\s*\]", json);
        Assert.Contains("\"fill\": null", json);
    }

    [Fact]
    public void Serialize_ErhältDieReihenfolge()
    {
        var doc = new AnnotationDocument
        {
            Objects =
            {
                new RectObject { Id = "1" },
                new ArrowObject { Id = "2" },
                new StepObject { Id = "3" },
            }
        };
        var back = AnnotationJson.Deserialize(AnnotationJson.Serialize(doc));
        Assert.Equal(new[] { "1", "2", "3" }, back.Objects.Select(o => o.Id));
    }

    [Fact]
    public void Deserialize_UnbekannteFormatNummer_WirftMitKlarerMeldung()
    {
        var ex = Assert.Throws<UnsupportedFormatException>(
            () => AnnotationJson.Deserialize("""{"format":2,"objects":[]}"""));
        Assert.Contains("2", ex.Message);
    }

    [Fact]
    public void Deserialize_UnbekannterObjekttyp_WirftStattStillZuVerlieren()
    {
        var ex = Assert.Throws<UnsupportedFormatException>(
            () => AnnotationJson.Deserialize("""{"format":1,"objects":[{"type":"sparkle"}]}"""));
        Assert.Contains("sparkle", ex.Message);
    }

    [Fact]
    public void NeueObjekteBekommenEineId()
    {
        Assert.False(string.IsNullOrEmpty(new RectObject().Id));
        Assert.NotEqual(new RectObject().Id, new RectObject().Id);
    }

    [Fact]
    public void Translate_VerschiebtAlleKoordinaten()
    {
        foreach (var o in TestDocuments.WithOneOfEveryKind().Objects)
        {
            var before = AnnotationJson.Serialize(new AnnotationDocument { Objects = { o } });
            o.Translate(10, -5);
            var after = AnnotationJson.Serialize(new AnnotationDocument { Objects = { o } });
            Assert.NotEqual(before, after);
            o.Translate(-10, 5);
            Assert.Equal(before, AnnotationJson.Serialize(new AnnotationDocument { Objects = { o } }));
        }
    }

    [Fact]
    public void Deserialize_FehlendesTypFeld_Wirft()
    {
        Assert.Throws<UnsupportedFormatException>(
            () => AnnotationJson.Deserialize("""{"format":1,"objects":[{"id":"x"}]}"""));
    }

    [Fact]
    public void Deserialize_FehlendesFormatFeld_Wirft()
    {
        Assert.Throws<UnsupportedFormatException>(() => AnnotationJson.Deserialize("""{"objects":[]}"""));
    }

    [Theory]
    [InlineData("""{"format":"1","objects":[]}""")]
    [InlineData("""{"format":1.5,"objects":[]}""")]
    [InlineData("""{"format":1,""")]
    [InlineData("[]")]
    public void Deserialize_KaputtesOderNichtGanzzahligesFormat_WirftUnsupportedFormat(string json)
    {
        Assert.Throws<UnsupportedFormatException>(() => AnnotationJson.Deserialize(json));
    }

    [Fact]
    public void Deserialize_KaputtesJson_BehältInnereException()
    {
        var ex = Assert.Throws<UnsupportedFormatException>(() => AnnotationJson.Deserialize("{"));
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public void Standardwerte_GemeinsameDefaults()
    {
        var o = new RectObject();
        Assert.Equal("#1F5C3A", o.Color);
        Assert.Equal(4, o.Width);
        Assert.Equal(1, o.Opacity);
        Assert.Equal(DashStyle.Solid, o.Dash);
        Assert.False(o.Shadow);
    }

    [Fact]
    public void Standardwerte_Highlight_FarbeGemeinsamUndDurchscheinend()
    {
        var h = new HighlightObject();
        Assert.Equal("#1F5C3A", h.Color);
        Assert.Equal(0.4, h.Opacity);
    }

    [Fact]
    public void CropRect_ToRect()
    {
        Assert.Equal(new Rect(1, 2, 3, 4), new CropRect(1, 2, 3, 4).ToRect());
    }
}
