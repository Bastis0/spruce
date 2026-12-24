using Spruce.Core.Geometry;
using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class WorkspaceWindowBoundsTests
{
    private static readonly Rect Main = new(0, 0, 1920, 1080);
    private static readonly Rect Second = new(1920, 0, 1280, 1024);

    [Fact]
    public void FitInto_LässtPassendeGrenzenUnverändert()
    {
        var b = new WorkspaceWindowBounds(100, 50, 900, 600);
        Assert.Equal(b, b.FitInto([Main], 400, 300));
    }

    [Fact]
    public void FitInto_HolztFenstervonGetrenntemMonitorZurück()
    {
        var b = new WorkspaceWindowBounds(-3000, 4000, 900, 600);
        Assert.Equal(new WorkspaceWindowBounds(0, 480, 900, 600), b.FitInto([Main], 400, 300));
    }

    [Fact]
    public void FitInto_WähltDenMonitorMitDerGrößtenÜberlappung()
    {
        var b = new WorkspaceWindowBounds(1900, 100, 800, 600); // mostly on the second monitor
        Assert.Equal(new WorkspaceWindowBounds(1920, 100, 800, 600), b.FitInto([Main, Second], 400, 300));
    }

    [Fact]
    public void FitInto_BegrenztGrößeAufMonitorUndMindestgröße()
    {
        Assert.Equal(new WorkspaceWindowBounds(0, 0, 1920, 1080), new WorkspaceWindowBounds(0, 0, 5000, 5000).FitInto([Main], 400, 300));
        Assert.Equal(new WorkspaceWindowBounds(10, 10, 400, 300), new WorkspaceWindowBounds(10, 10, 20, 20).FitInto([Main], 400, 300));
    }

    [Fact]
    public void FitInto_OhneMonitorlisteBleibtAlles()
    {
        var b = new WorkspaceWindowBounds(-5, -5, 100, 100);
        Assert.Equal(b, b.FitInto([], 400, 300));
    }

    [Fact]
    public void FitInto_BehältDenMaximiertZustand()
    {
        var b = new WorkspaceWindowBounds(-3000, 0, 900, 600, Maximized: true);
        Assert.True(b.FitInto([Main], 400, 300).Maximized);
    }
}
