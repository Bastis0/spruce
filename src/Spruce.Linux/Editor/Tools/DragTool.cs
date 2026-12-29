using Avalonia.Input;
using System.Linq;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>
/// Shared flow of the tools that size an object by dragging. Nothing happens until the pointer has moved
/// <see cref="DragStartPixels"/> screen pixels; then the object is created from the tool's remembered properties and follows
/// the pointer live. Release commits the whole gesture as one undo step and selects the object; Esc abandons it without
/// a trace. A press and release without a real drag creates nothing unless the tool says <see cref="CreatesOnClick"/>.
/// </summary>
public abstract class DragTool<T>(string id, string caption, Key shortcut, StandardCursorType cursor, string iconData) : ToolBase(id, caption, shortcut, cursor, iconData)
    where T : AnnotationObject
{
    private Point start;
    private bool pressed;
    private bool dragging;
    private string? objectId;

    /// <summary>The object whose properties this tool remembers (the property bar edits it while nothing is selected).</summary>
    protected abstract T NewPrototype(DefaultSeed seed);

    public sealed override AnnotationObject? CreatePrototype(DefaultSeed seed) => NewPrototype(seed);

    /// <summary>True when the finished drag is too small to see (a zero-length arrow, a box thinner than 2 px): nothing is created.</summary>
    protected virtual bool IsDegenerate(T obj) => false;

    /// <summary>Brings the object into the shape the drag from <paramref name="start"/> to <paramref name="current"/> describes.</summary>
    protected abstract void Shape(EditorViewModel vm, T obj, Point start, Point current);

    /// <summary>Last touch-up inside the gesture after the final <see cref="Shape"/>.</summary>
    protected virtual void Finish(EditorViewModel vm, T obj) { }

    /// <summary>After the drag the in-place text editor opens on the new object, which then completes or cancels the gesture.</summary>
    protected virtual bool OpensTextEditor => false;

    /// <summary>A click without dragging creates a default-sized object (<see cref="ShapeClick"/>) instead of nothing.</summary>
    protected virtual bool CreatesOnClick => false;

    protected virtual void ShapeClick(EditorViewModel vm, T obj, Point at) { }

    public override void OnPress(EditorViewModel vm, Point p)
    {
        start = p;
        pressed = true;
        dragging = false;
        objectId = null;
    }

    public override void OnDrag(EditorViewModel vm, Point p)
    {
        if (!pressed) return;
        if (!dragging)
        {
            if (DragGeometry.Distance(p, start) * vm.ViewScale < DragStartPixels) return;
            dragging = true;
            vm.BeginGesture();
            var created = (T)vm.CreateObject(Id);
            Shape(vm, created, start, p);
            if (!vm.Mutate(d => d.Objects.Add(created)))
            {
                vm.EndGesture(); // read-only document
                pressed = dragging = false;
                return;
            }
            objectId = created.Id;
            return;
        }
        Update(vm, p, finish: false);
    }

    public override void OnRelease(EditorViewModel vm, Point p)
    {
        if (!pressed) return;
        pressed = false;
        if (!dragging)
        {
            if (CreatesOnClick) CreateAtClick(vm, p);
            return;
        }

        dragging = false;
        Update(vm, p, finish: true);
        var id = objectId!;
        if (vm.Document.Objects.FirstOrDefault(o => o.Id == id) is not T finished || IsDegenerate(finished))
        {
            vm.CancelGesture(); // dragged back to nothing, or exactly along an axis: an invisible object is no drawing
            return;
        }
        vm.Select([id]);
        if (OpensTextEditor && vm.RequestTextEdit(id, isNew: true)) return; // the editor ends the gesture
        vm.EndGesture();
    }

    public override void OnCancel(EditorViewModel vm)
    {
        if (dragging) vm.CancelGesture();
        pressed = dragging = false;
    }

    private void Update(EditorViewModel vm, Point p, bool finish) =>
        vm.Mutate(d =>
        {
            if (d.Objects.FirstOrDefault(o => o.Id == objectId) is not T obj) return;
            Shape(vm, obj, start, p);
            if (finish) Finish(vm, obj);
        });

    private void CreateAtClick(EditorViewModel vm, Point p)
    {
        var created = (T)vm.CreateObject(Id);
        ShapeClick(vm, created, p);
        vm.BeginGesture();
        if (!vm.Mutate(d => d.Objects.Add(created)))
        {
            vm.EndGesture();
            return;
        }
        vm.Select([created.Id]);
        if (!(OpensTextEditor && vm.RequestTextEdit(created.Id, isNew: true))) vm.EndGesture();
    }
}
