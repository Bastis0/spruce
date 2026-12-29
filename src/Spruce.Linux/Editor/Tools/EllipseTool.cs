using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Ellipse in the box between two corners; Shift makes it a circle.</summary>
public sealed class EllipseTool() : DragTool<EllipseObject>("ellipse", "Ellipse", Key.E, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M3.5,12 A8.5,6.5 0 1 0 20.5,12 A8.5,6.5 0 1 0 3.5,12 Z";

    protected override EllipseObject NewPrototype(DefaultSeed seed) => new EllipseObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(EllipseObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, EllipseObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, ShiftHeld);
}
