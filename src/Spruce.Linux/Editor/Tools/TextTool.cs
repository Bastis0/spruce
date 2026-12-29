using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>
/// Text box: dragging sizes it, a plain click makes a default-sized one at the click point. Either way the in-place text
/// editor opens right away; the box and its text are one undo step.
/// </summary>
public sealed class TextTool() : DragTool<TextObject>("text", "Text", Key.T, StandardCursorType.Ibeam, Icon)
{
    private const string Icon = "M5,7.5 V5 H19 V7.5 M12,5 V19 M9,19 H15";

    protected override TextObject NewPrototype(DefaultSeed seed) => new TextObject { Color = seed.Color };

    public const double DefaultWidth = 200;
    public const double DefaultHeight = 40;
    public const double MinWidth = 40;
    public const double MinHeight = 28;

    protected override bool OpensTextEditor => true;
    protected override bool CreatesOnClick => true;

    protected override void Shape(EditorViewModel vm, TextObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.AtLeast(DragGeometry.Box(start, current, false), MinWidth, MinHeight);

    protected override void ShapeClick(EditorViewModel vm, TextObject obj, Point at) =>
        obj.Bounds = DragGeometry.ClampInside(new Rect(at.X, at.Y, DefaultWidth, DefaultHeight), vm.ImageWidth, vm.ImageHeight);
}
