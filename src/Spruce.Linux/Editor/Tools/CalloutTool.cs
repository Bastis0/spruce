using Avalonia.Input;
using System;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Speech bubble: like the text tool, with a pointer that starts below the box (drag its grip to aim it).</summary>
public sealed class CalloutTool() : DragTool<CalloutObject>("callout", "Sprechblase", Key.B, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M6,4 H18 A2,2 0 0 1 20,6 V13 A2,2 0 0 1 18,15 H11 L7,20 V15 H6 A2,2 0 0 1 4,13 V6 A2,2 0 0 1 6,4 Z";

    protected override CalloutObject NewPrototype(DefaultSeed seed) => new CalloutObject { Color = seed.Color, Width = seed.Width };

    public const double DefaultWidth = 200;
    public const double DefaultHeight = 64;
    public const double MinWidth = 60;
    public const double MinHeight = 36;
    private const double TailLength = 26;

    protected override bool OpensTextEditor => true;
    protected override bool CreatesOnClick => true;

    protected override void Shape(EditorViewModel vm, CalloutObject obj, Point start, Point current) =>
        Place(vm, obj, DragGeometry.AtLeast(DragGeometry.Box(start, current, false), MinWidth, MinHeight));

    protected override void ShapeClick(EditorViewModel vm, CalloutObject obj, Point at) =>
        Place(vm, obj, DragGeometry.ClampInside(new Rect(at.X, at.Y, DefaultWidth, DefaultHeight), vm.ImageWidth, vm.ImageHeight));

    private static void Place(EditorViewModel vm, CalloutObject obj, Rect box)
    {
        obj.Bounds = box;
        var tail = new Point(box.X + box.W * 0.25, box.Y + box.H + TailLength);
        obj.Tail = new Point(Math.Min(tail.X, vm.ImageWidth), Math.Min(tail.Y, vm.ImageHeight));
    }
}
