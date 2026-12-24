using System;
using Spruce.App.Capture;

namespace Spruce.App.Tests;

/// <summary>The foreground watch of the full-screen overlays (B3).</summary>
public sealed class OverlayWatchTests
{
    private static readonly IntPtr Own = new(100);
    private static readonly IntPtr Other = new(200);

    [Fact]
    public void KeinVordergrundfenster_WirdIgnoriert() =>
        Assert.Equal((false, Own), FrozenScreenOverlayWindow.CheckForeground(IntPtr.Zero, Own, Own));

    [Fact]
    public void EigenesFenster_WirdDasErwartete() =>
        Assert.Equal((false, Own), FrozenScreenOverlayWindow.CheckForeground(Own, Own, Other));

    [Fact]
    public void FremdesFenster_BeendetDieUeberlagerung() =>
        Assert.Equal((true, Own), FrozenScreenOverlayWindow.CheckForeground(Other, Own, Own));

    [Fact]
    public void DasErwarteteFremdeFenster_BeendetNicht() =>
        Assert.Equal((false, Other), FrozenScreenOverlayWindow.CheckForeground(Other, Own, Other));
}
