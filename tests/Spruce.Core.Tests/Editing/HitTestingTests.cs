using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Editing;

public class HitTestingTests
{
    private static AnnotationDocument Doc(params AnnotationObject[] objects) => TestHelpers.Doc(objects);

    [Fact]
    public void Topmost_LiefertDasZuletztGezeichneteObjekt()
    {
        var below = new RectObject { Id = "unten", Bounds = new Rect(0, 0, 100, 100), Fill = "#FF0000" };
        var above = new RectObject { Id = "oben", Bounds = new Rect(20, 20, 100, 100), Fill = "#00FF00" };

        Assert.Equal("oben", HitTesting.Topmost(Doc(below, above), new Point(50, 50), 2)?.Id);
        Assert.Equal("unten", HitTesting.Topmost(Doc(below, above), new Point(5, 5), 2)?.Id);
        Assert.Null(HitTesting.Topmost(Doc(below, above), new Point(300, 300), 2));
    }

    [Fact]
    public void Topmost_TrifftDieLinieEinesUngefuelltenRechtecks_NichtDessenInneres()
    {
        var rect = new RectObject { Id = "r", Bounds = new Rect(10, 10, 200, 100), Width = 4 };
        var doc = Doc(rect);

        Assert.Equal("r", HitTesting.Topmost(doc, new Point(10, 60), 3)?.Id);   // left edge
        Assert.Equal("r", HitTesting.Topmost(doc, new Point(110, 111), 3)?.Id); // bottom edge, just outside
        Assert.Null(HitTesting.Topmost(doc, new Point(110, 60), 3));            // inside
    }

    [Fact]
    public void Topmost_TrifftDasInnereEinesGefuelltenRechtecks()
    {
        var rect = new RectObject { Id = "r", Bounds = new Rect(10, 10, 200, 100), Fill = "#112233" };

        Assert.Equal("r", HitTesting.Topmost(Doc(rect), new Point(110, 60), 3)?.Id);
    }

    [Fact]
    public void Topmost_UngefuellteEllipse_TrifftNurDenRing()
    {
        var e = new EllipseObject { Id = "e", Bounds = new Rect(0, 0, 200, 100), Width = 4 };
        var doc = Doc(e);

        Assert.Equal("e", HitTesting.Topmost(doc, new Point(0, 50), 3)?.Id);
        Assert.Equal("e", HitTesting.Topmost(doc, new Point(100, 0), 3)?.Id);
        Assert.Null(HitTesting.Topmost(doc, new Point(100, 50), 3));
        Assert.Null(HitTesting.Topmost(doc, new Point(1, 1), 3)); // corner of the box, outside the ellipse
    }

    [Fact]
    public void Topmost_TrifftLinieUndPfeilAmStrich()
    {
        var line = new LineObject { Id = "l", From = new Point(0, 0), To = new Point(100, 0), Width = 4 };
        var arrow = new ArrowObject { Id = "a", From = new Point(0, 50), To = new Point(100, 50), Width = 4 };
        var doc = Doc(line, arrow);

        Assert.Equal("l", HitTesting.Topmost(doc, new Point(50, 3), 2)?.Id);
        Assert.Equal("a", HitTesting.Topmost(doc, new Point(50, 49), 2)?.Id);
        Assert.Null(HitTesting.Topmost(doc, new Point(50, 25), 2));
    }

    [Fact]
    public void Topmost_BeruecksichtigtDieDrehung()
    {
        // A 200x20 bar rotated by 90 degrees around (100, 10) stands upright.
        var bar = new RectObject { Id = "b", Bounds = new Rect(0, 0, 200, 20), Fill = "#000000", RotationDegrees = 90 };
        var doc = Doc(bar);

        Assert.Equal("b", HitTesting.Topmost(doc, new Point(100, -80), 1)?.Id);
        Assert.Null(HitTesting.Topmost(doc, new Point(10, 10), 1));
    }

    [Fact]
    public void Topmost_TrifftSchrittKreisUndRegionen()
    {
        var step = new StepObject { Id = "s", At = new Point(50, 50), Size = 32 };
        var redact = new RedactObject { Id = "x", Bounds = new Rect(200, 200, 50, 50) };

        Assert.Equal("s", HitTesting.Topmost(Doc(step, redact), new Point(60, 50), 1)?.Id);
        Assert.Null(HitTesting.Topmost(Doc(step, redact), new Point(70, 70), 1)); // inside the box, outside the circle
        Assert.Equal("x", HitTesting.Topmost(Doc(step, redact), new Point(210, 210), 1)?.Id);
    }

    [Fact]
    public void Topmost_TrifftSprechblaseUndIhrenZeiger()
    {
        var c = new CalloutObject { Id = "c", Bounds = new Rect(100, 100, 120, 60), Tail = new Point(160, 260) };

        Assert.Equal("c", HitTesting.Topmost(Doc(c), new Point(130, 130), 1)?.Id);
        Assert.Equal("c", HitTesting.Topmost(Doc(c), new Point(160, 230), 3)?.Id); // on the way to the tail
    }

    [Fact]
    public void Topmost_FreihandOhnePunkte_StuerztNichtAb()
    {
        var f = new FreehandObject { Id = "f" };
        Assert.Null(HitTesting.Topmost(Doc(f), new Point(0, 0), 3));
        f.Points.Add(new Point(10, 10));
        Assert.Equal("f", HitTesting.Topmost(Doc(f), new Point(11, 10), 3)?.Id);
    }

    [Fact]
    public void Topmost_TrifftFreihandStrich()
    {
        var f = new FreehandObject { Id = "f", Width = 4 };
        f.Points.AddRange([new Point(0, 0), new Point(50, 0), new Point(50, 50)]);

        Assert.Equal("f", HitTesting.Topmost(Doc(f), new Point(25, 2), 2)?.Id);
        Assert.Null(HitTesting.Topmost(Doc(f), new Point(10, 40), 2));
    }

    [Fact]
    public void Topmost_GeschlossenesPolygon_TrifftDieSchlusskanteAberNichtDasInnere()
    {
        var f = new FreehandObject { Id = "f", Width = 4, Closed = true };
        f.Points.AddRange([new Point(0, 0), new Point(100, 0), new Point(100, 100)]);

        Assert.Equal("f", HitTesting.Topmost(Doc(f), new Point(50, 50), 2)?.Id); // closing edge (0,0)-(100,100)
        Assert.Null(HitTesting.Topmost(Doc(f), new Point(80, 40), 2)); // inside the triangle, away from every edge
    }

    [Fact]
    public void Topmost_TrifftDieLupeAmZielUndAmQuellrahmen()
    {
        var m = new MagnifierObject { Id = "m", SourceBounds = new Rect(0, 0, 40, 40), TargetBounds = new Rect(200, 0, 120, 120) };

        Assert.Equal("m", HitTesting.Topmost(Doc(m), new Point(250, 60), 1)?.Id);
        Assert.Equal("m", HitTesting.Topmost(Doc(m), new Point(0, 20), 3)?.Id);
        Assert.Null(HitTesting.Topmost(Doc(m), new Point(20, 20), 1)); // inside the source frame only
    }

    [Fact]
    public void HandleAt_ErkenntDieEndpunkteEinesPfeils()
    {
        var arrow = new ArrowObject { From = new Point(10, 10), To = new Point(110, 60) };

        Assert.Equal(Handle.Start, HitTesting.HandleAt(arrow, new Point(12, 9), 6));
        Assert.Equal(Handle.End, HitTesting.HandleAt(arrow, new Point(108, 62), 6));
        Assert.Null(HitTesting.HandleAt(arrow, new Point(60, 35), 6));
    }

    [Fact]
    public void HandleAt_ErkenntDenZeigerEinerSprechblase()
    {
        var c = new CalloutObject { Bounds = new Rect(100, 100, 120, 60), Tail = new Point(160, 260) };

        Assert.Equal(Handle.Tail, HitTesting.HandleAt(c, new Point(162, 258), 6));
        Assert.Equal(Handle.BottomRight, HitTesting.HandleAt(c, new Point(220, 160), 6));
    }

    [Fact]
    public void HandlesOf_RechteckHatAchtGriffeUndDrehgriff()
    {
        var r = new RectObject { Bounds = new Rect(100, 100, 80, 40) };

        var handles = HitTesting.HandlesOf(r);

        Assert.Equal(9, handles.Count);
        Assert.Equal(Handle.TopLeft, HitTesting.HandleAt(r, new Point(100, 100), 4));
        Assert.Equal(Handle.Right, HitTesting.HandleAt(r, new Point(180, 120), 4));
        Assert.Equal(Handle.Rotate, HitTesting.HandleAt(r, handles.Single(h => h.Handle == Handle.Rotate).Position, 4));
    }

    [Fact]
    public void HandlesOf_KeineDrehungFuerUnkenntlichmachungLupeUndSchritt()
    {
        AnnotationObject[] objects =
        [
            new ObfuscateObject { Bounds = new Rect(0, 0, 50, 50) },
            new RedactObject { Bounds = new Rect(0, 0, 50, 50) },
            new MagnifierObject { SourceBounds = new Rect(0, 0, 20, 20), TargetBounds = new Rect(60, 0, 40, 40) },
            new StepObject { At = new Point(10, 10) },
        ];

        foreach (var obj in objects)
        {
            Assert.DoesNotContain(HitTesting.HandlesOf(obj), h => h.Handle == Handle.Rotate);
            Assert.False(HitTesting.CanRotate(obj));
        }
    }

    [Fact]
    public void HandlesOf_SchrittHatVierEckgriffe()
    {
        var step = new StepObject { At = new Point(50, 50), Size = 32 };

        Assert.Equal(
            [(Handle.TopLeft, new Point(34, 34)), (Handle.TopRight, new Point(66, 34)), (Handle.BottomRight, new Point(66, 66)), (Handle.BottomLeft, new Point(34, 66))],
            HitTesting.HandlesOf(step));
    }

    [Fact]
    public void HandleAt_SchrittBleibtInDerMitteVerschiebbar_AuchStarkVerkleinert()
    {
        var step = new StepObject { At = new Point(50, 50), Size = 32 };

        Assert.Equal(Handle.BottomRight, HitTesting.HandleAt(step, new Point(68, 67), 8));
        Assert.Null(HitTesting.HandleAt(step, new Point(50, 50), 80)); // view zoomed to 10 %: the grips must not cover the circle
        Assert.Null(HitTesting.HandleAt(step, new Point(56, 54), 80));
    }

    [Fact]
    public void HandlesOf_FreihandHatKeineGroessenGriffe()
    {
        var free = new FreehandObject();
        free.Points.AddRange([new Point(0, 0), new Point(40, 30)]);

        Assert.Single(HitTesting.HandlesOf(free));
        Assert.Equal(Handle.Rotate, HitTesting.HandlesOf(free)[0].Handle);
    }

    [Fact]
    public void HandlesOf_FolgenDerDrehung()
    {
        var r = new RectObject { Bounds = new Rect(0, 0, 100, 20), RotationDegrees = 90 };

        var topLeft = HitTesting.HandlesOf(r).Single(h => h.Handle == Handle.TopLeft).Position;

        // (0,0) rotated 90 degrees clockwise around (50,10) -> (60,-40)
        Assert.Equal(60, topLeft.X, 6);
        Assert.Equal(-40, topLeft.Y, 6);
    }

    [Fact]
    public void BoundsOf_EnthaeltDieLinienstaerke()
    {
        var r = new RectObject { Bounds = new Rect(10, 10, 100, 50), Width = 6 };
        var bounds = HitTesting.BoundsOf(r);

        Assert.Equal(7, bounds.X, 6);
        Assert.Equal(7, bounds.Y, 6);
        Assert.Equal(106, bounds.W, 6);
        Assert.Equal(56, bounds.H, 6);
    }

    [Fact]
    public void BoundsOf_PfeilUmschliesstBeidePunkte()
    {
        var a = new ArrowObject { From = new Point(100, 80), To = new Point(20, 10), Width = 4 };
        var bounds = HitTesting.BoundsOf(a);

        Assert.True(bounds.X <= 18 && bounds.Y <= 8);
        Assert.True(bounds.X + bounds.W >= 102 && bounds.Y + bounds.H >= 82);
    }
}
