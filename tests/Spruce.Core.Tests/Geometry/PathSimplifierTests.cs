using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class PathSimplifierTests
{
    [Fact]
    public void GeradeLinie_BehaeltNurAnfangUndEnde()
    {
        var points = Enumerable.Range(0, 20).Select(i => new Point(i * 3, i * 3)).ToList();

        var result = PathSimplifier.Simplify(points, 1);

        Assert.Equal([points[0], points[^1]], result);
    }

    [Fact]
    public void Ecke_BleibtErhalten()
    {
        var points = new List<Point>();
        for (var i = 0; i <= 10; i++) points.Add(new Point(i * 5, 0));
        for (var i = 1; i <= 10; i++) points.Add(new Point(50, i * 5));

        var result = PathSimplifier.Simplify(points, 1);

        Assert.Equal([new Point(0, 0), new Point(50, 0), new Point(50, 50)], result);
    }

    [Fact]
    public void AbweichungUnterToleranz_WirdGeglaettet_UeberToleranz_BleibtErhalten()
    {
        var small = new List<Point> { new(0, 0), new(10, 0.8), new(20, 0) };
        var large = new List<Point> { new(0, 0), new(10, 3), new(20, 0) };

        Assert.Equal(2, PathSimplifier.Simplify(small, 1).Count);
        Assert.Equal(3, PathSimplifier.Simplify(large, 1).Count);
    }

    [Fact]
    public void KurzeListen_WerdenUnveraendertZurueckgegeben()
    {
        Assert.Empty(PathSimplifier.Simplify([], 1));
        Assert.Equal([new Point(1, 2)], PathSimplifier.Simplify([new Point(1, 2)], 1));
        Assert.Equal([new Point(1, 2), new Point(3, 4)], PathSimplifier.Simplify([new Point(1, 2), new Point(3, 4)], 1));
    }

    [Fact]
    public void Anfang_Ende_UndReihenfolge_BleibenErhalten()
    {
        var points = Enumerable.Range(0, 100).Select(i => new Point(i, Math.Sin(i / 8.0) * 20)).ToList();

        var result = PathSimplifier.Simplify(points, 1);

        Assert.Equal(points[0], result[0]);
        Assert.Equal(points[^1], result[^1]);
        Assert.True(result.Count < points.Count);
        Assert.True(result.Zip(result.Skip(1), (a, b) => a.X < b.X).All(x => x));
    }

    [Fact]
    public void GleicheEndpunkte_GeschlosseneForm_VerliertDieSpitzeNicht()
    {
        var points = new List<Point> { new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(0, 0) };

        var result = PathSimplifier.Simplify(points, 1);

        Assert.Equal(5, result.Count);
    }
}
