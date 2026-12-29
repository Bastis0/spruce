using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Arrow from the press point to the pointer; Shift snaps the direction to 15° steps, Ctrl locks it horizontal or vertical.</summary>
public sealed class ArrowTool() : DragTool<ArrowObject>("arrow", "Pfeil", Key.A, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M5,19 L18,6 M9.5,5.5 L18.5,5.5 L18.5,14.5";

    protected override ArrowObject NewPrototype(DefaultSeed seed) => new ArrowObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(ArrowObject obj) => DragGeometry.IsDegenerateLine(obj.From, obj.To);

    protected override void Shape(EditorViewModel vm, ArrowObject obj, Point start, Point current)
    {
        obj.From = start;
        obj.To = DragGeometry.EndPoint(start, current, LineConstraint);
    }
}
