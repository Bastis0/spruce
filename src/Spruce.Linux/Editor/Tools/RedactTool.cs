using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Opaque bar that covers an area (the "Störer").</summary>
public sealed class RedactTool() : DragTool<RedactObject>("redact", "Störer", Key.S, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M3,8 H21 V16 H3 Z M3,10 H21 M3,12 H21 M3,14 H21";

    protected override RedactObject NewPrototype(DefaultSeed seed) => new RedactObject { Fill = "#000000" };

    public override bool PersistsColorToSettings => false;

    protected override bool IsDegenerate(RedactObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, RedactObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, false);
}
