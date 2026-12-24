using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class DragGeometryTests
{
    [Fact]
    public void Box_MitShift_WirdQuadrat_UndWaechstVomStartWeg()
    {
        var box = DragGeometry.Box(new Point(50, 50), new Point(10, 80), true);

        Assert.Equal(new Rect(10, 50, 40, 40), box);
    }

    [Fact]
    public void Box_OhneShift_NormalisiertDieRichtung()
    {
        Assert.Equal(new Rect(300, 200, 100, 100), DragGeometry.Box(new Point(400, 300), new Point(300, 200), false));
    }

    [Theory]
    [InlineData(100, 20, 15)]
    [InlineData(100, 60, 30)]
    [InlineData(10, 100, 90)]
    [InlineData(-100, 3, 180)]
    public void EndPoint_MitShift_RastetAuf15GradEin_UndBehaeltDieLaenge(double dx, double dy, double expectedDegrees)
    {
        var end = DragGeometry.EndPoint(new Point(0, 0), new Point(dx, dy), true);

        var degrees = Math.Atan2(end.Y, end.X) * 180 / Math.PI;
        Assert.Equal(expectedDegrees, Math.Abs(degrees), 6);
        Assert.Equal(Math.Sqrt(dx * dx + dy * dy), Math.Sqrt(end.X * end.X + end.Y * end.Y), 6);
    }

    [Fact]
    public void EndPoint_OhneShift_BleibtUnveraendert()
    {
        Assert.Equal(new Point(13, 7), DragGeometry.EndPoint(new Point(0, 0), new Point(13, 7), false));
    }

    [Fact]
    public void ClampInside_SchiebtInsBild_ZiehtNichtAuf_UndStartetBeiNullWennZuGross()
    {
        Assert.Equal(new Rect(680, 420, 120, 80), DragGeometry.ClampInside(new Rect(750, 480, 120, 80), 800, 500));
        Assert.Equal(new Rect(0, 10, 900, 80), DragGeometry.ClampInside(new Rect(10, 10, 900, 80), 800, 500));
        Assert.Equal(new Rect(100, 100, 50, 50), DragGeometry.ClampInside(new Rect(100, 100, 50, 50), 800, 500));
    }

    [Fact]
    public void AtLeast_VergroessertNurKleineMasse()
    {
        Assert.Equal(new Rect(5, 5, 40, 28), DragGeometry.AtLeast(new Rect(5, 5, 10, 3), 40, 28));
        Assert.Equal(new Rect(5, 5, 100, 50), DragGeometry.AtLeast(new Rect(5, 5, 100, 50), 40, 28));
    }

    [Theory]
    [InlineData(0, 0, 0, 0, true)]
    [InlineData(0, 0, 1.9, 0, true)]
    [InlineData(0, 0, 2, 0, false)]
    [InlineData(5, 5, 5, 40, false)]
    public void Linie_IstEntartetUnter2Pixeln(double x1, double y1, double x2, double y2, bool degenerate) =>
        Assert.Equal(degenerate, DragGeometry.IsDegenerateLine(new Point(x1, y1), new Point(x2, y2)));

    [Theory]
    [InlineData(100, 30, 100, 0)]    // closer to horizontal
    [InlineData(30, 100, 0, 100)]    // closer to vertical
    [InlineData(-80, 10, -80, 0)]
    [InlineData(5, -70, 0, -70)]
    [InlineData(50, 50, 50, 0)]      // a tie is horizontal
    [InlineData(-40, 40, -40, 0)]
    [InlineData(0, 0, 0, 0)]
    public void AxisLock_LiegtWaagerechtOderSenkrecht_DieNaehereAchseGewinnt(double dx, double dy, double expectedDx, double expectedDy)
    {
        var from = new Point(200, 300);

        var end = DragGeometry.AxisLock(from, new Point(200 + dx, 300 + dy));

        Assert.Equal(new Point(200 + expectedDx, 300 + expectedDy), end);
    }

    [Fact]
    public void EndPoint_Achse_GewinntVorWinkelrasten()
    {
        // 20 degrees would snap to 15 with Shift; the axis lock ignores that
        var to = new Point(100, 36.4);

        Assert.Equal(new Point(100, 0), DragGeometry.EndPoint(new Point(0, 0), to, LineConstraint.Axis));
        Assert.Equal(DragGeometry.EndPoint(new Point(0, 0), to, true), DragGeometry.EndPoint(new Point(0, 0), to, LineConstraint.Angle15));
        Assert.Equal(to, DragGeometry.EndPoint(new Point(0, 0), to, LineConstraint.None));
    }

    [Theory]
    [InlineData(false, false, LineConstraint.None)]
    [InlineData(true, false, LineConstraint.Angle15)]
    [InlineData(false, true, LineConstraint.Axis)]
    [InlineData(true, true, LineConstraint.Axis)]
    public void Constraint_StrgGewinntVorUmschalt(bool shift, bool ctrl, LineConstraint expected) =>
        Assert.Equal(expected, DragGeometry.Constraint(shift, ctrl));

    [Theory]
    [InlineData(10, 10, 100, 0, true)]
    [InlineData(10, 10, 0, 100, true)]
    [InlineData(10, 10, 1.5, 50, true)]
    [InlineData(10, 10, 2, 2, false)]
    [InlineData(10, 10, 100, 50, false)]
    public void Box_IstEntartetWennEineSeiteUnter2PixelnIst(double x, double y, double w, double h, bool degenerate) =>
        Assert.Equal(degenerate, DragGeometry.IsDegenerateBox(new Rect(x, y, w, h)));
}
