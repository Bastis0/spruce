using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class MagnifierTargetTests
{
    [Fact]
    public void Ziel_IstDoppeltSoGross_UndLiegtSchraegRechtsUnterDerQuelle()
    {
        var target = MagnifierTarget.Place(new Rect(100, 100, 60, 40), 2, 1000, 800);

        Assert.Equal(120, target.W);
        Assert.Equal(80, target.H);
        Assert.Equal(172, target.X); // right of the source: 100 + 60 + 12 gap
        Assert.Equal(152, target.Y);
    }

    [Fact]
    public void Ziel_WirdInsBildGeschoben_WennEsRechtsUndUntenUeberstehenWuerde()
    {
        var target = MagnifierTarget.Place(new Rect(900, 700, 60, 40), 2, 1000, 800);

        Assert.Equal(1000 - 120, target.X);
        Assert.Equal(800 - 80, target.Y);
    }

    [Fact]
    public void Ziel_GroesserAlsDasBild_StartetAmBildrand()
    {
        var target = MagnifierTarget.Place(new Rect(10, 10, 300, 200), 2, 400, 300);

        Assert.Equal(0, target.X);
        Assert.Equal(0, target.Y);
        Assert.Equal(600, target.W);
    }
}
