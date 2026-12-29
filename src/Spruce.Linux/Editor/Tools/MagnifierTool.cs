using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>
/// The drag marks the SOURCE area; the enlarged target box (2x) appears to its lower right, kept inside the image. Both
/// boxes can be adjusted afterwards with the selection tool.
/// </summary>
public sealed class MagnifierTool() : DragTool<MagnifierObject>("magnifier", "Lupe", Key.M, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M10.5,3.5 A6.5,6.5 0 1 0 10.5,16.5 A6.5,6.5 0 1 0 10.5,3.5 Z M15.3,15.3 L20.5,20.5 M8,10 H13 M10.5,7.5 V12.5";

    protected override MagnifierObject NewPrototype(DefaultSeed seed) => new MagnifierObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(MagnifierObject obj) => DragGeometry.IsDegenerateBox(obj.SourceBounds);

    public const double Zoom2x = 2;

    protected override void Shape(EditorViewModel vm, MagnifierObject obj, Point start, Point current)
    {
        obj.SourceBounds = DragGeometry.Box(start, current, ShiftHeld);
        obj.Zoom = Zoom2x;
        obj.TargetBounds = MagnifierTarget.Place(obj.SourceBounds, Zoom2x, vm.ImageWidth, vm.ImageHeight);
    }
}
