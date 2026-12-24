using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class VirtualScreenTests
{
    [Fact]
    public void Bounds_UmschließtAlleMonitore()
    {
        var b = VirtualScreen.Bounds(new[] { new PixelRect(0, 0, 1920, 1080), new PixelRect(1920, 0, 2560, 1440) });
        Assert.Equal(new PixelRect(0, 0, 4480, 1440), b);
    }

    [Fact]
    public void Bounds_MitMonitorLinksDesHauptmonitors_BeginntNegativ()
    {
        var b = VirtualScreen.Bounds(new[] { new PixelRect(0, 0, 1920, 1080), new PixelRect(-2560, 0, 2560, 1440) });
        Assert.Equal(new PixelRect(-2560, 0, 4480, 1440), b);
    }

    [Fact]
    public void Bounds_MitMonitorUeberDemHauptmonitor_BeginntNegativInY()
    {
        var b = VirtualScreen.Bounds(new[] { new PixelRect(0, 0, 1920, 1080), new PixelRect(0, -1080, 1920, 1080) });
        Assert.Equal(new PixelRect(0, -1080, 1920, 2160), b);
    }

    [Fact]
    public void Bounds_OhneMonitore_WirftArgumentException()
    {
        Assert.Throws<ArgumentException>(() => VirtualScreen.Bounds(Array.Empty<PixelRect>()));
    }

    [Fact]
    public void ToBitmapPoint_RechnetDenNegativenUrsprungHeraus()
    {
        var v = new PixelRect(-2560, 0, 4480, 1440);
        Assert.Equal(new PixelPoint(0, 0), VirtualScreen.ToBitmapPoint(new PixelPoint(-2560, 0), v));
        Assert.Equal(new PixelPoint(2560, 0), VirtualScreen.ToBitmapPoint(new PixelPoint(0, 0), v));
    }

    [Fact]
    public void ToBitmapRect_VerschiebtOhneGrößeZuÄndern()
    {
        var v = new PixelRect(-2560, -100, 4480, 1540);
        Assert.Equal(new PixelRect(2610, 150, 300, 200), VirtualScreen.ToBitmapRect(new PixelRect(50, 50, 300, 200), v));
    }

    // L-shaped layout: primary at 0,0 and a second monitor up and to the right; gaps at top-left and bottom-right.
    private static readonly PixelRect[] LShape = [new(0, 0, 1920, 1080), new(1920, -1080, 1920, 1080)];

    [Fact]
    public void IntersectsAnyMonitor_RechteckAufMonitor_IstGueltig() =>
        Assert.True(VirtualScreen.IntersectsAnyMonitor(new PixelRect(100, 100, 50, 50), LShape));

    [Fact]
    public void IntersectsAnyMonitor_RechteckInDerLuecke_IstUngueltig()
    {
        Assert.False(VirtualScreen.IntersectsAnyMonitor(new PixelRect(100, -500, 50, 50), LShape));
        Assert.False(VirtualScreen.IntersectsAnyMonitor(new PixelRect(2500, 200, 50, 50), LShape));
    }

    [Fact]
    public void IntersectsAnyMonitor_RechteckUeberLueckeUndMonitor_IstGueltig() =>
        Assert.True(VirtualScreen.IntersectsAnyMonitor(new PixelRect(1800, -200, 300, 300), LShape));

    [Fact]
    public void IntersectsAnyMonitor_AusserhalbUndLeer_IstUngueltig()
    {
        Assert.False(VirtualScreen.IntersectsAnyMonitor(new PixelRect(9000, 9000, 10, 10), LShape));
        Assert.False(VirtualScreen.IntersectsAnyMonitor(new PixelRect(10, 10, 0, 5), LShape));
    }
}
