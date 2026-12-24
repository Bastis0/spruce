using System;
using System.Windows.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.App.Editor.Tools;

/// <summary>
/// Polygon: a click adds a corner, so a polygon is not one mouse gesture like the drag tools. The first click starts a
/// <see cref="PolygonMode"/>, which then owns mouse and keys (corners, live segment, Enter / double-click / click on the first
/// corner to close, Esc, Backspace) and commits one closed <see cref="FreehandObject"/> as a single undo step.
/// </summary>
public sealed class PolygonTool() : ToolBase("polygon", "Polygon", Key.P, Cursors.Cross, Icon)
{
    private const string Icon = "M10.5,3 L20.5,8.5 L17.5,20 L8,21 L3.5,11 Z";

    private Point? closedAt;
    private long closedTick;

    public override AnnotationObject? CreatePrototype(DefaultSeed seed) =>
        new FreehandObject { Color = seed.Color, Width = seed.Width, Closed = true };

    public override void OnPress(EditorViewModel vm, Point p)
    {
        if (vm.IsReadOnly)
        {
            vm.StatusMessage = vm.ReadOnlyReason ?? "Schreibgeschützt – nichts kann geändert werden.";
            return;
        }
        if (IsSecondPressOfClosingDoubleClick(vm, p)) return;
        vm.BeginCanvasMode(new PolygonMode(vm, Id, p, at =>
        {
            closedAt = at;
            closedTick = Environment.TickCount64;
        }));
    }

    /// <summary>
    /// A double-click on the first corner: its first press closed the polygon, so its second press reaches the tool again and
    /// must not start a new one-corner polygon.
    /// </summary>
    private bool IsSecondPressOfClosingDoubleClick(EditorViewModel vm, Point p)
    {
        if (closedAt is not { } at) return false;
        closedAt = null;
        return Environment.TickCount64 - closedTick <= System.Windows.Forms.SystemInformation.DoubleClickTime
            && DragGeometry.Distance(at, p) * vm.ViewScale <= Math.Max(System.Windows.Forms.SystemInformation.DoubleClickSize.Width, 4);
    }

    public override void OnDrag(EditorViewModel vm, Point p) { }

    public override void OnRelease(EditorViewModel vm, Point p) { }
}
