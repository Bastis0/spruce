using Spruce.Core.Geometry;
using Spruce.Linux.Capture;

namespace Spruce.Linux.Tests;

public class OverlayTests
{
    // Bastian's desk: DP-5, DP-4, eDP (scale 1.6). The picture covers all of them at the highest scale.
    private static readonly PixelRect[] Desk = [new(0, 0, 2560, 1440), new(2560, 130, 3440, 1440), new(6000, 267, 1875, 1173)];

    [Fact]
    public void JederMonitorteil_LiegtImBild_UndUeberschneidetKeinenAnderen()
    {
        var parts = Desk.Select(s => OverlayMapping.ScreenPart(s, Desk, 12600, 2512)).ToList();

        foreach (var p in parts) Assert.True(p.X >= 0 && p.Y >= 0 && p.X + p.W <= 12600 && p.Y + p.H <= 2512, p.ToString());
        Assert.Null(PixelRectMath.Intersect(parts[0], parts[1]));
        Assert.Null(PixelRectMath.Intersect(parts[1], parts[2]));
    }

    [Fact]
    public void MonitorLinksVomHauptmonitor_BeginntBeiNull()
    {
        PixelRect[] screens = [new(-1920, 0, 1920, 1080), new(0, 0, 1920, 1080)];

        Assert.Equal(new PixelRect(0, 0, 1920, 1080), OverlayMapping.ScreenPart(screens[0], screens, 3840, 1080));
        Assert.Equal(new PixelRect(1920, 0, 1920, 1080), OverlayMapping.ScreenPart(screens[1], screens, 3840, 1080));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1875, 1173, 2999, 1876)] // the far corner stays inside the picture
    [InlineData(-20, 5000, 0, 1876)]
    [InlineData(100, 100, 160, 160)]
    public void Fensterpunkt_WirdZumBildpunkt(double x, double y, int ex, int ey) =>
        Assert.Equal(new PixelPoint(ex, ey), OverlayMapping.ToImagePoint(x, y, 1875, 1173, new PixelRect(0, 0, 3000, 1877)));

    private static OverlayState State() => new(new PixelRect(100, 0, 800, 600));

    [Fact]
    public void Ziehen_SchliesstBeideEndpunkteEin()
    {
        var s = State();
        s.Press(new PixelPoint(300, 200));
        s.Move(new PixelPoint(210, 250));

        Assert.Equal(new PixelRect(210, 200, 91, 51), s.Release(new PixelPoint(210, 250)));
    }

    [Fact]
    public void KlickOhneZiehen_NimmtDenGanzenMonitor()
    {
        var s = State();
        s.Press(new PixelPoint(300, 200));

        Assert.Equal(new PixelRect(100, 0, 800, 600), s.Release(new PixelPoint(301, 200)));
    }

    [Fact]
    public void Pfeiltasten_BewegenDasFadenkreuz_UndBleibenImMonitor()
    {
        var s = State();
        s.Move(new PixelPoint(100, 0));
        s.Nudge(-10, -10);
        Assert.Equal(new PixelPoint(100, 0), s.Cursor);

        s.Press(s.Cursor);
        s.Nudge(10, 1);
        Assert.Equal(new PixelRect(100, 0, 11, 2), s.Active);
    }

    [Fact]
    public void LoslassenNachPfeiltasten_BehaeltDieVerschobeneStelle()
    {
        var s = State();
        s.Press(new PixelPoint(200, 100));
        s.Move(new PixelPoint(300, 200));
        s.Nudge(5, 0);

        // the mouse has not moved, so its old position must not undo the arrow keys
        Assert.Equal(new PixelRect(200, 100, 106, 101), s.Release(new PixelPoint(300, 200)));
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("select -5 7 30 40")]
    public void Protokoll_HinUndZurueck(string line)
    {
        Assert.True(OverlayProtocol.TryRead(line, out var selection));
        Assert.Equal(line, OverlayProtocol.Write(selection));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("select 1 2 3")]
    [InlineData("select 1 2 0 4")]
    [InlineData("select a b c d")]
    public void Protokoll_Muell_WirdAbgelehnt(string? line) => Assert.False(OverlayProtocol.TryRead(line, out _));
}
