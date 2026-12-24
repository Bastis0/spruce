using Spruce.Core.Geometry;
using Xunit;

namespace Spruce.Core.Tests.Geometry;

public class TrayCornerTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1920, 1080);

    [Fact]
    public void TaskleisteUnten_FensterUntenRechts()
    {
        var work = new PixelRect(0, 0, 1920, 1032); // taskbar 48 px at the bottom
        Assert.Equal(new PixelPoint(1920 - 960 - 12, 1032 - 640 - 12), TrayCorner.Place(Monitor, work, 960, 640, 12));
    }

    [Fact]
    public void TaskleisteOben_FensterObenRechts()
    {
        var work = new PixelRect(0, 48, 1920, 1032);
        Assert.Equal(new PixelPoint(1920 - 960 - 12, 48 + 12), TrayCorner.Place(Monitor, work, 960, 640, 12));
    }

    [Fact]
    public void TaskleisteLinks_FensterUntenLinks()
    {
        var work = new PixelRect(64, 0, 1856, 1080);
        Assert.Equal(new PixelPoint(64 + 12, 1080 - 640 - 12), TrayCorner.Place(Monitor, work, 960, 640, 12));
    }

    [Fact]
    public void TaskleisteRechts_FensterUntenRechts()
    {
        var work = new PixelRect(0, 0, 1856, 1080);
        Assert.Equal(new PixelPoint(1856 - 960 - 12, 1080 - 640 - 12), TrayCorner.Place(Monitor, work, 960, 640, 12));
    }

    [Fact]
    public void MonitorLinksVomHauptmonitor_RechnetMitNegativenKoordinaten()
    {
        var monitor = new PixelRect(-2560, 0, 2560, 1440);
        var work = new PixelRect(-2560, 0, 2560, 1392);
        Assert.Equal(new PixelPoint(-960 - 12, 1392 - 640 - 12), TrayCorner.Place(monitor, work, 960, 640, 12));
    }

    [Fact]
    public void ZuGrossesFenster_BleibtMitLinkerObererEckeImArbeitsbereich()
    {
        var work = new PixelRect(0, 0, 1280, 680);
        Assert.Equal(new PixelPoint(0, 0), TrayCorner.Place(new PixelRect(0, 0, 1280, 720), work, 1500, 900, 12));
    }
}
