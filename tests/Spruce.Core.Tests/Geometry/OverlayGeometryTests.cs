using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class OverlayGeometryTests
{
    [Fact]
    public void Normalize_ZiehenInBeideRichtungen_ErgibtGleichesRechteckInklusiveEndpixel()
    {
        var expected = new PixelRect(10, 20, 11, 6);
        Assert.Equal(expected, PixelRectMath.Normalize(new PixelPoint(10, 20), new PixelPoint(20, 25)));
        Assert.Equal(expected, PixelRectMath.Normalize(new PixelPoint(20, 25), new PixelPoint(10, 20)));
    }

    [Fact]
    public void Normalize_EinzelnerPunkt_IstEinPixelGroß()
    {
        Assert.Equal(new PixelRect(5, 5, 1, 1), PixelRectMath.Normalize(new PixelPoint(5, 5), new PixelPoint(5, 5)));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 2, true)]
    [InlineData(3, 1, false)]
    [InlineData(1, 3, false)]
    [InlineData(3, 3, false)]
    public void IsClick_NurUnterDreiMalDreiPixeln(int w, int h, bool expected)
    {
        Assert.Equal(expected, PixelRectMath.IsClick(new PixelRect(0, 0, w, h)));
    }

    [Fact]
    public void Intersect_UeberlappendUndGetrennt()
    {
        Assert.Equal(new PixelRect(5, 5, 5, 5), PixelRectMath.Intersect(new PixelRect(0, 0, 10, 10), new PixelRect(5, 5, 10, 10)));
        Assert.Null(PixelRectMath.Intersect(new PixelRect(0, 0, 10, 10), new PixelRect(10, 0, 5, 5)));
    }

    [Fact]
    public void Subtract_OhneUeberlappung_GibtAOunveraendertZurueck()
    {
        var a = new PixelRect(0, 0, 10, 10);
        Assert.Equal(new[] { a }, PixelRectMath.Subtract(a, new PixelRect(20, 20, 5, 5)));
    }

    [Fact]
    public void Subtract_LochInDerMitte_ErgibtVierStuecke_DieGenauDieRestflaecheDecken()
    {
        var a = new PixelRect(0, 0, 10, 10);
        var parts = PixelRectMath.Subtract(a, new PixelRect(3, 3, 4, 4));
        Assert.Equal(4, parts.Count);
        Assert.Equal(100 - 16, parts.Sum(p => p.W * p.H));
        foreach (var p in parts) Assert.Null(PixelRectMath.Intersect(p, new PixelRect(3, 3, 4, 4)));
    }

    [Fact]
    public void Subtract_VollstaendigVerdeckt_ErgibtNichts()
    {
        Assert.Empty(PixelRectMath.Subtract(new PixelRect(2, 2, 3, 3), new PixelRect(0, 0, 10, 10)));
    }

    [Fact]
    public void Inflate_VergroessertNachAllenSeiten()
    {
        Assert.Equal(new PixelRect(-2, -2, 14, 14), PixelRectMath.Inflate(new PixelRect(0, 0, 10, 10), 2));
    }

    [Fact]
    public void Clamp_HaeltPunktImRechteck()
    {
        var r = new PixelRect(-100, 0, 200, 50);
        Assert.Equal(new PixelPoint(-100, 49), PixelRectMath.Clamp(new PixelPoint(-500, 99), r));
        Assert.Equal(new PixelPoint(99, 0), PixelRectMath.Clamp(new PixelPoint(300, -4), r));
    }

    [Fact]
    public void MagnifierPlacement_ZeigerWeitWeg_BleibtUntenRechts()
    {
        var area = new PixelRect(0, 0, 1920, 1080);
        var box = MagnifierPlacement.Place(new PixelPoint(100, 100), area, 184, 204);
        Assert.Equal(new PixelRect(1920 - 16 - 184, 1080 - 16 - 204, 184, 204), box);
    }

    [Fact]
    public void MagnifierPlacement_ZeigerNaeherAlsZweihundertPixel_SpringtNachObenLinks()
    {
        var area = new PixelRect(0, 0, 1920, 1080);
        var box = MagnifierPlacement.Place(new PixelPoint(1700, 900), area, 184, 204);
        Assert.Equal(new PixelRect(16, 16, 184, 204), box);
    }

    [Fact]
    public void MagnifierPlacement_BeideEckenZuNah_NimmtDieEntfernteste()
    {
        var area = new PixelRect(0, 0, 400, 300);
        var box = MagnifierPlacement.Place(new PixelPoint(50, 40), area, 184, 204);
        Assert.Equal(new PixelRect(200, 80, 184, 204), box); // bottom right: 155 px away, the other corners are closer
    }

    [Fact]
    public void FirstContaining_NimmtDasOberste_UndKenntRaender()
    {
        var rects = new[] { new PixelRect(0, 0, 10, 10), new PixelRect(0, 0, 100, 100) };
        Assert.Equal(rects[0], PixelRectMath.FirstContaining(rects, new PixelPoint(9, 9)));
        Assert.Equal(rects[1], PixelRectMath.FirstContaining(rects, new PixelPoint(10, 10)));
        Assert.Null(PixelRectMath.FirstContaining(rects, new PixelPoint(100, 100)));
    }

    [Fact]
    public void MagnifierPlacement_NutztDenUrsprungDesMonitors()
    {
        var area = new PixelRect(-2560, 0, 2560, 1440);
        var box = MagnifierPlacement.Place(new PixelPoint(-2500, 10), area, 184, 204);
        Assert.Equal(new PixelRect(-16 - 184, 1440 - 16 - 204, 184, 204), box);
    }
}
