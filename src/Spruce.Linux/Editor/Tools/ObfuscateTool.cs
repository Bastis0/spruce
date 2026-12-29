using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Pixelates or blurs an area (mode and strength come from the property bar).</summary>
public sealed class ObfuscateTool() : DragTool<ObfuscateObject>("obfuscate", "Unkenntlich", Key.U, StandardCursorType.Cross, Icon)
{
    private const string Icon = "M4,4 H11 V11 H4 Z M13,4 H20 V11 H13 Z M4,13 H11 V20 H4 Z M13,13 H20 V20 H13 Z M6,6.5 H9 M15,15.5 H18 M15,6.5 H18 M6,15.5 H9";

    protected override ObfuscateObject NewPrototype(DefaultSeed seed) => new ObfuscateObject();

    protected override bool IsDegenerate(ObfuscateObject obj) => DragGeometry.IsDegenerateBox(obj.Bounds);

    protected override void Shape(EditorViewModel vm, ObfuscateObject obj, Point start, Point current) =>
        obj.Bounds = DragGeometry.Box(start, current, false);
}
