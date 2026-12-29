using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Rectangle between two corners; Shift makes it a square.</summary>
public sealed class RectTool() : DragTool<RectObject>("rect", "Rechteck", Key.R, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M4,6 H20 V18 H4 Z";

    protected override RectObject NewPrototype(DefaultSeed seed) => new RectObject { Color = seed.Color, Width = seed.Width };

    protected override bool IsDegenerate(RectObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, RectObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, ShiftHeld);
}
