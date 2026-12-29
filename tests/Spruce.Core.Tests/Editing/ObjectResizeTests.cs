using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Editing;

public class ObjectResizeTests
{
    [Fact]
    public void Rechteck_RechterGriff_VeraendertNurDieBreite()
    {
        var r = new RectObject { Bounds = new Rect(10, 10, 100, 50) };

        ObjectResize.Apply(r, Handle.Right, new Point(210, 999));

        Assert.Equal(new Rect(10, 10, 200, 50), r.Bounds);
    }

    [Fact]
    public void Rechteck_ObenLinks_HaeltDieGegenueberliegendeEckeFest()
    {
        var r = new RectObject { Bounds = new Rect(10, 10, 100, 50) };

        ObjectResize.Apply(r, Handle.TopLeft, new Point(30, 20));

        Assert.Equal(new Rect(30, 20, 80, 40), r.Bounds);
    }

    [Fact]
    public void Rechteck_UeberDieGegenseiteHinaus_WirdNormalisiert()
    {
        var r = new RectObject { Bounds = new Rect(10, 10, 100, 50) };

        ObjectResize.Apply(r, Handle.Right, new Point(0, 30));

        Assert.Equal(0, r.Bounds.X, 6);
        Assert.Equal(10, r.Bounds.W, 6);
    }

    [Fact]
    public void Rechteck_HatMindestgroesse()
    {
        var r = new RectObject { Bounds = new Rect(10, 10, 100, 50) };

        ObjectResize.Apply(r, Handle.Right, new Point(10, 30));

        Assert.True(r.Bounds.W >= 1);
    }

    [Fact]
    public void Pfeil_StartUndEnde_SetztenDenPunkt()
    {
        var a = new ArrowObject { From = new Point(0, 0), To = new Point(50, 50) };

        ObjectResize.Apply(a, Handle.Start, new Point(5, 6));
        ObjectResize.Apply(a, Handle.End, new Point(70, 80));

        Assert.Equal(new Point(5, 6), a.From);
        Assert.Equal(new Point(70, 80), a.To);
    }

    [Fact]
    public void Linie_Gedreht_BleibtDerGegenpunktAmSelbenOrt()
    {
        var l = new LineObject { From = new Point(0, 0), To = new Point(100, 0), RotationDegrees = 90 };
        var before = HitTesting.HandlesOf(l).Single(h => h.Handle == Handle.Start).Position;

        ObjectResize.Apply(l, Handle.End, new Point(50, 120));

        var after = HitTesting.HandlesOf(l);
        Assert.Equal(before.X, after.Single(h => h.Handle == Handle.Start).Position.X, 6);
        Assert.Equal(before.Y, after.Single(h => h.Handle == Handle.Start).Position.Y, 6);
        Assert.Equal(50, after.Single(h => h.Handle == Handle.End).Position.X, 6);
        Assert.Equal(120, after.Single(h => h.Handle == Handle.End).Position.Y, 6);
    }

    [Fact]
    public void Sprechblase_Zeigergriff_BewegtNurDenZeiger()
    {
        var c = new CalloutObject { Bounds = new Rect(100, 100, 120, 60), Tail = new Point(160, 260) };

        ObjectResize.Apply(c, Handle.Tail, new Point(300, 300));

        Assert.Equal(new Point(300, 300), c.Tail);
        Assert.Equal(new Rect(100, 100, 120, 60), c.Bounds);
    }

    [Fact]
    public void GedrehtesRechteck_HaeltDieGegenueberliegendeEckeAmSelbenOrt()
    {
        var r = new RectObject { Bounds = new Rect(0, 0, 100, 40), RotationDegrees = 90 };
        var fixedCorner = HitTesting.HandlesOf(r).Single(h => h.Handle == Handle.BottomRight).Position;
        var grab = HitTesting.HandlesOf(r).Single(h => h.Handle == Handle.Left).Position;

        // the Left handle of a 90 degree rotated rectangle lies at its world-top; pull it 20 px further up
        ObjectResize.Apply(r, Handle.Left, new Point(grab.X, grab.Y - 20));

        var corner = HitTesting.HandlesOf(r).Single(h => h.Handle == Handle.BottomRight).Position;
        Assert.Equal(fixedCorner.X, corner.X, 6);
        Assert.Equal(fixedCorner.Y, corner.Y, 6);
        Assert.Equal(120, r.Bounds.W, 6);
    }

    [Fact]
    public void Drehgriff_SetztDenWinkelRelativZurSenkrechten()
    {
        var r = new RectObject { Bounds = new Rect(0, 0, 100, 100) };

        ObjectResize.Apply(r, Handle.Rotate, new Point(150, 50)); // straight right of the center

        Assert.Equal(90, r.RotationDegrees, 6);
    }

    [Fact]
    public void Drehgriff_IgnoriertNichtDrehbareObjekte()
    {
        var r = new RedactObject { Bounds = new Rect(0, 0, 100, 100) };

        ObjectResize.Apply(r, Handle.Rotate, new Point(150, 50));

        Assert.Equal(0, r.RotationDegrees);
    }

    [Fact]
    public void Lupe_ZielUndQuelleSindGetrenntGroessenveraenderbar()
    {
        var m = new MagnifierObject { SourceBounds = new Rect(0, 0, 40, 40), TargetBounds = new Rect(200, 0, 120, 120) };

        ObjectResize.Apply(m, Handle.BottomRight, new Point(400, 200));
        ObjectResize.ApplySource(m, Handle.BottomRight, new Point(60, 60));

        Assert.Equal(new Rect(200, 0, 200, 200), m.TargetBounds);
        Assert.Equal(new Rect(0, 0, 60, 60), m.SourceBounds);
    }

    [Theory]
    [InlineData(Handle.TopLeft, 70, 75)]
    [InlineData(Handle.TopRight, 130, 75)]
    [InlineData(Handle.BottomRight, 130, 125)]
    [InlineData(Handle.BottomLeft, 70, 125)]
    public void Schritt_EckgriffAendertDieGroesse_DerMittelpunktBleibt(Handle handle, double x, double y)
    {
        var s = new StepObject { At = new Point(100, 100), Size = 32 };

        ObjectResize.Apply(s, handle, new Point(x, y));

        Assert.Equal(new Point(100, 100), s.At); // the step keeps pointing at its spot
        Assert.Equal(60, s.Size);                // the farther axis counts: 30 px from the center
    }

    [Fact]
    public void Schritt_GroesseBleibtInDenGrenzenUndGanzzahlig()
    {
        var s = new StepObject { At = new Point(100, 100), Size = 32 };

        ObjectResize.Apply(s, Handle.BottomRight, new Point(500, 500));
        Assert.Equal(StepObject.MaxSize, s.Size);

        ObjectResize.Apply(s, Handle.BottomRight, new Point(100, 100));
        Assert.Equal(StepObject.MinSize, s.Size);

        ObjectResize.Apply(s, Handle.BottomRight, new Point(120.3, 110));
        Assert.Equal(41, s.Size);
    }
}
