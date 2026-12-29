using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Semi-transparent marker over an area.</summary>
public sealed class HighlightTool() : DragTool<HighlightObject>("highlight", "Hervorhebung", Key.H, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M14.5,4 L20,9.5 L10.5,19 L5,19 L5,13.5 Z M10,8.5 L15.5,14 M4,21.5 H20";

    protected override HighlightObject NewPrototype(DefaultSeed seed) => new HighlightObject { Color = "#F9AB00" };

    public override bool PersistsColorToSettings => false;

    public override bool SnapsToGrid => false; // the marker is drawn freely over text, not along grid lines

    protected override bool IsDegenerate(HighlightObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, HighlightObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, false);
}
