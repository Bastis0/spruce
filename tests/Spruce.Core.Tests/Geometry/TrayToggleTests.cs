using Spruce.Core.Geometry;
using Xunit;

namespace Spruce.Core.Tests.Geometry;

/// <summary>
/// A left click on the tray icon opens the collection; a second click closes it again. Clicking the icon always takes the
/// focus from the window first, so "was it in front a moment ago" decides — not "is it active now".
/// </summary>
public class TrayToggleTests
{
    private static readonly DateTime Now = new(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FensterGeschlossen_WirdGeoeffnet() =>
        Assert.Equal(TrayToggle.Action.Open, TrayToggle.Decide(isOpen: false, isMinimized: false, isActive: false, lastDeactivated: null, Now));

    [Fact]
    public void FensterWarGeradeVorn_UndDerKlickNahmIhmDenFokus_WirdGeschlossen() =>
        Assert.Equal(TrayToggle.Action.Close, TrayToggle.Decide(true, false, false, Now.AddMilliseconds(-120), Now));

    [Fact]
    public void FensterIstNochAktiv_WirdGeschlossen() =>
        Assert.Equal(TrayToggle.Action.Close, TrayToggle.Decide(true, false, true, null, Now));

    [Fact]
    public void FensterLiegtHinterAnderen_KommtNachVorn() =>
        Assert.Equal(TrayToggle.Action.Open, TrayToggle.Decide(true, false, false, Now.AddSeconds(-20), Now));

    [Fact]
    public void FensterNieAktivGewesen_KommtNachVorn() =>
        Assert.Equal(TrayToggle.Action.Open, TrayToggle.Decide(true, false, false, null, Now));

    [Fact]
    public void FensterMinimiert_KommtNachVorn() =>
        Assert.Equal(TrayToggle.Action.Open, TrayToggle.Decide(true, true, false, Now.AddMilliseconds(-50), Now));

    [Fact]
    public void ZweiterKlickEinesDoppelklicks_WirdIgnoriert() =>
        Assert.Equal(TrayToggle.Action.Ignore,
            TrayToggle.Decide(true, false, true, null, Now, openedByClick: Now.AddMilliseconds(-200), doubleClickTime: TimeSpan.FromMilliseconds(500)));

    [Fact]
    public void KlickNachDerDoppelklickZeit_SchliesstWieder() =>
        Assert.Equal(TrayToggle.Action.Close,
            TrayToggle.Decide(true, false, false, Now.AddMilliseconds(-100), Now, openedByClick: Now.AddSeconds(-3), doubleClickTime: TimeSpan.FromMilliseconds(500)));
}
