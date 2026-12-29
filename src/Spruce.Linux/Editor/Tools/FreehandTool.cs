using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Free line: collects points at least 2 image pixels apart and simplifies the stroke on release (tolerance 1 px).</summary>
public sealed class FreehandTool() : DragTool<FreehandObject>("freehand", "Freihand", Key.F, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M3.5,16 C5,9 8,8 9.5,12 C11,16 13.5,16 15,11 C16,8 18.5,7 20.5,9";

    protected override FreehandObject NewPrototype(DefaultSeed seed) => new FreehandObject { Color = seed.Color, Width = seed.Width };

    public override bool SnapsToGrid => false; // a snapped stroke would be a staircase

    public const double MinPointDistance = 2;
    public const double SimplifyTolerance = 1;

    protected override void Shape(EditorViewModel vm, FreehandObject obj, Point start, Point current)
    {
        if (obj.Points.Count == 0) obj.Points.Add(start);
        if (DragGeometry.Distance(obj.Points[^1], current) >= MinPointDistance) obj.Points.Add(current);
    }

    protected override void Finish(EditorViewModel vm, FreehandObject obj)
    {
        var last = obj.Points[^1];
        var simplified = PathSimplifier.Simplify(obj.Points, SimplifyTolerance);
        // a tiny stroke (a few screen pixels at high zoom) must still have two points to be a line
        if (simplified.Count < 2) simplified.Add(new Point(last.X + 0.1, last.Y));
        obj.Points.Clear();
        obj.Points.AddRange(simplified);
    }
}
