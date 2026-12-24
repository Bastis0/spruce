using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class GridGeometryTests
{
    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(9.9, 20, 0)]
    [InlineData(10, 20, 20)]     // a tie goes towards larger values
    [InlineData(29, 20, 20)]
    [InlineData(31, 20, 40)]
    [InlineData(-9, 20, 0)]
    [InlineData(-11, 20, -20)]
    [InlineData(-10, 20, 0)]
    [InlineData(-30, 20, -20)]   // a tie goes towards larger values (towards zero here)
    [InlineData(-31, 20, -40)]
    [InlineData(12, 5, 10)]
    [InlineData(13, 5, 15)]
    [InlineData(149, 100, 100)]
    [InlineData(151, 100, 200)]
    public void Snap_Wert_GehtAufDenNaechstenRasterpunkt(double value, int spacing, double expected) =>
        Assert.Equal(expected, GridGeometry.Snap(value, spacing));

    [Fact]
    public void Snap_Punkt_RastetBeideAchsenEin_UndFolgtDemAbstand()
    {
        Assert.Equal(new Point(40, -20), GridGeometry.Snap(new Point(37.2, -14), 20));
        Assert.Equal(new Point(35, -15), GridGeometry.Snap(new Point(37.2, -14), 5));
        Assert.Equal(new Point(0, 0), GridGeometry.Snap(new Point(37.2, -14), 100));
    }

    [Fact]
    public void Snap_IstIdempotent_UndRasterpunkteBleibenStehen()
    {
        var once = GridGeometry.Snap(new Point(123.4, 77.7), 20);

        Assert.Equal(once, GridGeometry.Snap(once, 20));
    }

    [Fact]
    public void Snap_UngueltigerAbstand_WirdBegrenzt()
    {
        Assert.Equal(new Point(0, 0), GridGeometry.Snap(new Point(2, 2), 0));          // clamped to 5
        Assert.Equal(new Point(100, 100), GridGeometry.Snap(new Point(60, 60), 1000)); // clamped to 100
    }

    [Theory]
    [InlineData(100, 20, new[] { 20, 40, 60, 80 })]   // the picture edge itself (0 and 100) is the frame, not a grid line
    [InlineData(101, 20, new[] { 20, 40, 60, 80, 100 })]
    [InlineData(20, 20, new int[0])]
    [InlineData(21, 20, new[] { 20 })]
    [InlineData(0, 20, new int[0])]
    public void InteriorLines_SindDieVielfachenImBild(int extent, int spacing, int[] expected) =>
        Assert.Equal(expected, GridGeometry.InteriorLines(extent, spacing).ToArray());

    [Theory]
    [InlineData(20, 1.0, true)]
    [InlineData(5, 0.8, true)]    // exactly 4 device pixels
    [InlineData(5, 0.79, false)]
    [InlineData(20, 0.19, false)]
    [InlineData(20, 2.0, true)]
    public void IsDrawable_BrauchtMindestensVierGeraetepixelAbstand(int spacing, double zoom, bool expected) =>
        Assert.Equal(expected, GridGeometry.IsDrawable(spacing, zoom));

    [Theory]
    [InlineData(10.0, 10.5)]
    [InlineData(10.49, 10.5)]
    [InlineData(10.99, 10.5)]
    [InlineData(0.0, 0.5)]
    [InlineData(-0.2, -0.5)]
    public void CrispLine_LiegtInDerMitteEinesGeraetepixels(double device, double expected) =>
        Assert.Equal(expected, GridGeometry.CrispLine(device), 9);

    [Fact]
    public void DeviceLines_Bei125Prozent_RundenDenUrsprungUndLiegenAufPixelmitten()
    {
        // 100 % zoom on a 125 % monitor: 1 image pixel = 1 device pixel; the picture edge at device 30.0 + 0.4 is pixel 30
        var lines = GridGeometry.DeviceLines(101, 20, 30.4, 1.0).ToArray();

        Assert.Equal([50.5, 70.5, 90.5, 110.5, 130.5], lines);
    }

    [Fact]
    public void DeviceLines_Bei150Prozent_OriginHalbeAufrundenUndLinienZwischenPixelgrenzen()
    {
        // origin 31.5 device pixels rounds to 32 (the picture's pixel boundary); a zoom of 1.5 puts line 20 at 32 + 30
        var lines = GridGeometry.DeviceLines(61, 20, 31.5, 1.5).ToArray();

        Assert.Equal([62.5, 92.5, 122.5], lines);
        // the 40th image pixel boundary lies at 92.0: still the same device pixel column as the line (92..93)
    }

    [Fact]
    public void DeviceLines_OhneBruchteil_BleibenGleich()
    {
        Assert.Equal(GridGeometry.InteriorLines(100, 20).Select(x => 10 + x + 0.5), GridGeometry.DeviceLines(100, 20, 10, 1));
    }

    [Theory]
    [InlineData(-5, 5)]
    [InlineData(5, 5)]
    [InlineData(37, 37)]
    [InlineData(500, 100)]
    public void ClampSpacing_5Bis100(int value, int expected) => Assert.Equal(expected, GridGeometry.ClampSpacing(value));

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 10)]
    [InlineData(55, 55)]
    [InlineData(400, 100)]
    public void ClampOpacityPercent_10Bis100(int value, int expected) => Assert.Equal(expected, GridGeometry.ClampOpacityPercent(value));
}
