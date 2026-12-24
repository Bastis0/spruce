using System.Diagnostics;
using System.Linq;
using Spruce.App.Capture;
using Spruce.Core.Geometry;
using Xunit.Abstractions;

namespace Spruce.App.Tests;

/// <summary>
/// The window snapshot with child windows runs at every capture start (C1). This reads the real desktop (only queries,
/// no window, no input) and checks the cap and the time; the measured numbers go to the test output.
/// </summary>
public sealed class WindowSnapshotTests(ITestOutputHelper output)
{
    [Fact]
    public void Schnappschuss_IstBegrenztUndSchnell()
    {
        WindowDetector.Snapshot(); // warm-up (P/Invoke stubs)
        var watch = Stopwatch.StartNew();
        const int Runs = 5;
        WindowTree tree = WindowTree.Empty;
        for (var i = 0; i < Runs; i++) tree = WindowDetector.Snapshot();
        watch.Stop();

        var topLevel = tree.Nodes.Count(n => n.Parent < 0);
        var children = tree.Nodes.Count - topLevel;
        var perRun = watch.Elapsed.TotalMilliseconds / Runs;
        output.WriteLine($"Schnappschuss: {topLevel} Fenster, {children} Kindfenster, {perRun:0.0} ms je Lauf");

        Assert.True(children <= WindowTree.MaxChildren);
        Assert.All(tree.Nodes.Where(n => n.Parent >= 0), n => Assert.True(tree.Nodes[n.Parent].Bounds.W > 0));
        Assert.True(perRun < 250, $"Schnappschuss dauerte {perRun:0} ms");
    }
}
