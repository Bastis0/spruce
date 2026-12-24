using Spruce.Core.Annotations;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Annotations;

public class CropOperationTests
{
    [Fact]
    public void VerschiebtObjekteUmDenNeuenUrsprung()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects = { new RectObject { Id = "r1", Bounds = new Rect(100, 150, 200, 100) } },
        };
        CropOperation.Apply(doc, new CropRect(50, 50, 400, 300));
        Assert.Equal(new Rect(50, 100, 200, 100), ((RectObject)doc.Objects[0]).Bounds);
    }

    [Fact]
    public void ZweifacherZuschnitt_SummiertDieVerschiebung()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects = { new ArrowObject { Id = "a1", From = new Point(300, 300), To = new Point(400, 400) } },
        };
        CropOperation.Apply(doc, new CropRect(100, 100, 500, 400));
        CropOperation.Apply(doc, new CropRect(50, 50, 300, 200));
        var a = (ArrowObject)doc.Objects[0];
        Assert.Equal(new Point(150, 150), a.From);
        Assert.Equal(new Rect(150, 150, 300, 200), doc.Crop.ToRect());
    }

    [Fact]
    public void NochNichtZugeschnitten_ÜbernimmtDasRechteckUnverändert()
    {
        var doc = new AnnotationDocument { Crop = new CropRect(0, 0, 0, 0) };
        CropOperation.Apply(doc, new CropRect(20, 30, 400, 300));
        Assert.Equal(new CropRect(20, 30, 400, 300), doc.Crop);
    }

    [Fact]
    public void Combine_LiefertRechteckInOriginalKoordinaten()
    {
        var c = CropOperation.Combine(new CropRect(100, 100, 500, 400), new CropRect(50, 50, 300, 200));
        Assert.Equal(new CropRect(150, 150, 300, 200), c);
    }

    [Fact]
    public void Combine_OhneBestehendenZuschnitt_ÜbernimmtNeuenUnverändert()
    {
        var c = CropOperation.Combine(new CropRect(0, 0, 0, 0), new CropRect(7, 8, 30, 20));
        Assert.Equal(new CropRect(7, 8, 30, 20), c);
    }

    [Fact]
    public void VerschiebtAlleObjekttypen()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects =
            {
                new ArrowObject { From = new Point(100, 100), To = new Point(200, 200) },
                new LineObject { From = new Point(100, 100), To = new Point(200, 200) },
                new RectObject { Bounds = new Rect(100, 100, 50, 40) },
                new EllipseObject { Bounds = new Rect(100, 100, 50, 40) },
                new FreehandObject { Points = { new Point(100, 100), new Point(120, 130) } },
                new StepObject { At = new Point(100, 100) },
                new TextObject { Bounds = new Rect(100, 100, 50, 40) },
                new CalloutObject { Bounds = new Rect(100, 100, 50, 40), Tail = new Point(90, 90) },
                new HighlightObject { Bounds = new Rect(100, 100, 50, 40) },
                new ObfuscateObject { Bounds = new Rect(100, 100, 50, 40) },
                new RedactObject { Bounds = new Rect(100, 100, 50, 40) },
                new MagnifierObject { SourceBounds = new Rect(100, 100, 50, 40), TargetBounds = new Rect(300, 300, 100, 80) },
            },
        };
        CropOperation.Apply(doc, new CropRect(10, 20, 600, 400));

        Assert.Equal(12, doc.Objects.Count);
        Assert.Equal(new Point(90, 80), ((ArrowObject)doc.Objects[0]).From);
        Assert.Equal(new Point(190, 180), ((ArrowObject)doc.Objects[0]).To);
        Assert.Equal(new Point(90, 80), ((LineObject)doc.Objects[1]).From);
        Assert.Equal(new Point(190, 180), ((LineObject)doc.Objects[1]).To);
        Assert.Equal(new Rect(90, 80, 50, 40), ((RectObject)doc.Objects[2]).Bounds);
        Assert.Equal(new Rect(90, 80, 50, 40), ((EllipseObject)doc.Objects[3]).Bounds);
        Assert.Equal(new Point(90, 80), ((FreehandObject)doc.Objects[4]).Points[0]);
        Assert.Equal(new Point(90, 80), ((StepObject)doc.Objects[5]).At);
        Assert.Equal(new Rect(90, 80, 50, 40), ((TextObject)doc.Objects[6]).Bounds);
        var callout = (CalloutObject)doc.Objects[7];
        Assert.Equal(new Rect(90, 80, 50, 40), callout.Bounds);
        Assert.Equal(new Point(80, 70), callout.Tail);
        Assert.Equal(new Rect(90, 80, 50, 40), ((HighlightObject)doc.Objects[8]).Bounds);
        Assert.Equal(new Rect(90, 80, 50, 40), ((ObfuscateObject)doc.Objects[9]).Bounds);
        Assert.Equal(new Rect(90, 80, 50, 40), ((RedactObject)doc.Objects[10]).Bounds);
        var mag = (MagnifierObject)doc.Objects[11];
        Assert.Equal(new Rect(90, 80, 50, 40), mag.SourceBounds);
        Assert.Equal(new Rect(290, 280, 100, 80), mag.TargetBounds);
    }

    [Fact]
    public void FreihandPunkte_WandernEinzeln()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects = { new FreehandObject { Points = { new Point(10, 10), new Point(20, 35), new Point(30, 5) } } },
        };
        CropOperation.Apply(doc, new CropRect(5, 5, 100, 100));
        Assert.Equal(
            new[] { new Point(5, 5), new Point(15, 30), new Point(25, 0) },
            ((FreehandObject)doc.Objects[0]).Points.ToArray());
    }

    [Fact]
    public void LupeVerschiebtQuelleUndZiel()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects = { new MagnifierObject { SourceBounds = new Rect(50, 60, 20, 20), TargetBounds = new Rect(200, 220, 60, 60) } },
        };
        CropOperation.Apply(doc, new CropRect(10, 10, 400, 300));
        var m = (MagnifierObject)doc.Objects[0];
        Assert.Equal(new Rect(40, 50, 20, 20), m.SourceBounds);
        Assert.Equal(new Rect(190, 210, 60, 60), m.TargetBounds);
    }
    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-5, 10)]
    [InlineData(10, -1)]
    public void NullOderNegativeGroesse_WirdAbgelehnt_UndAendertNichts(int w, int h)
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects = { new RectObject { Id = "r", Bounds = new Rect(100, 100, 50, 50) } },
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => CropOperation.Apply(doc, new CropRect(20, 20, w, h)));

        Assert.Equal(new Rect(100, 100, 50, 50), ((RectObject)doc.Objects[0]).Bounds);
        Assert.Equal(new CropRect(0, 0, 800, 600), doc.Crop);
    }

    [Fact]
    public void Zuruecksetzen_BringtAlleObjekteAnDieOriginalstelle()
    {
        var doc = new AnnotationDocument
        {
            Crop = new CropRect(0, 0, 800, 600),
            Objects =
            {
                new RectObject { Id = "r", Bounds = new Rect(100, 150, 200, 100) },
                new ArrowObject { Id = "a", From = new Point(300, 300), To = new Point(400, 420) },
            },
        };
        CropOperation.Apply(doc, new CropRect(50, 60, 500, 400));

        CropOperation.Reset(doc, (800, 600));

        Assert.Equal(new Rect(100, 150, 200, 100), ((RectObject)doc.Objects[0]).Bounds);
        var arrow = (ArrowObject)doc.Objects[1];
        Assert.Equal(new Point(300, 300), arrow.From);
        Assert.Equal(new Point(400, 420), arrow.To);
        Assert.Equal(new CropRect(0, 0, 800, 600), doc.Crop);
    }

    [Fact]
    public void Zuruecksetzen_NachZweiZuschnitten_StelltDenOriginalzustandHer()
    {
        var doc = new AnnotationDocument
        {
            Objects = { new StepObject { Id = "s", At = new Point(320, 280) }, new RectObject { Id = "r", Bounds = new Rect(10, 20, 30, 40) } },
        };
        CropOperation.Apply(doc, new CropRect(100, 100, 500, 400));
        CropOperation.Apply(doc, new CropRect(50, 50, 300, 200));
        Assert.Equal(new CropRect(150, 150, 300, 200), doc.Crop);

        CropOperation.Reset(doc, (800, 600));

        Assert.Equal(new Point(320, 280), ((StepObject)doc.Objects[0]).At);
        Assert.Equal(new Rect(10, 20, 30, 40), ((RectObject)doc.Objects[1]).Bounds);
        Assert.Equal(new CropRect(0, 0, 800, 600), doc.Crop);
    }

    [Fact]
    public void Zuruecksetzen_OhneZuschnitt_LaesstAllesUnveraendert()
    {
        var doc = new AnnotationDocument { Objects = { new RectObject { Id = "r", Bounds = new Rect(10, 20, 30, 40) } } };

        CropOperation.Reset(doc, (800, 600));

        Assert.Equal(new Rect(10, 20, 30, 40), ((RectObject)doc.Objects[0]).Bounds);
        Assert.Equal(default, doc.Crop);
    }

    [Fact]
    public void Zuruecksetzen_HolltAuchObjekteZurueck_DieAusserhalbLagen()
    {
        var doc = new AnnotationDocument { Objects = { new RectObject { Id = "r", Bounds = new Rect(10, 10, 20, 20) } } };
        CropOperation.Apply(doc, new CropRect(400, 300, 100, 100)); // the rectangle now lies at (-390, -290)

        Assert.Equal(new Rect(-390, -290, 20, 20), ((RectObject)doc.Objects[0]).Bounds);
        CropOperation.Reset(doc, (800, 600));

        Assert.Equal(new Rect(10, 10, 20, 20), ((RectObject)doc.Objects[0]).Bounds);
    }
}
