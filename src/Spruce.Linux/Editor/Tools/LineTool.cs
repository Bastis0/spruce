using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Straight line; Shift snaps the direction to 15° steps, Ctrl locks it horizontal or vertical.</summary>
public sealed class LineTool() : DragTool<LineObject>("line", "Linie", Key.L, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M4.5,19.5 L19.5,4.5 M3.5,18.5 A1.4,1.4 0 1 0 3.5,21.3 A1.4,1.4 0 1 0 3.5,18.5 M20.5,2.7 A1.4,1.4 0 1 0 20.5,5.5 A1.4,1.4 0 1 0 20.5,2.7";

    protected override LineObject NewPrototype(DefaultSeed seed) => new LineObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(LineObject obj) => DragGeometry.IsDegenerateLine(obj.From, obj.To);

    protected override void Shape(EditorViewModel vm, LineObject obj, Point start, Point current)
    {
        obj.From = start;
        obj.To = DragGeometry.EndPoint(start, current, LineConstraint);
    }
}
