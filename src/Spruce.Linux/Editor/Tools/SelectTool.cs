using Avalonia.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Select, move, resize, rotate and rubber-band existing objects; a double-click on a text or callout edits its text.</summary>
public sealed class SelectTool() : ToolBase(EditorViewModel.SelectToolId, "Auswahl", Key.V, StandardCursorType.Arrow, Icon)
{
    private const string Icon = "M6,3 L6,19.5 L10.2,15.6 L13.2,22 L15.8,20.8 L12.9,14.6 L18.5,14.2 Z";
    private const double RotateSnapDegrees = 15;

    private enum Mode { None, Move, Resize, ResizeSource, Band }

    private Mode mode;
    private Point start;
    private bool dragging;
    private AnnotationObject? target;
    private Handle handle;
    private HashSet<string> bandBase = [];
    private Point moveOrigin;
    private double movedX, movedY;
    private long lastPressTick;
    private string? lastPressId;
    private Point lastPressPoint;

    public override bool DrawsObjects => false;

    public override AnnotationObject? CreatePrototype(DefaultSeed seed) => null;

    public override void OnPress(EditorViewModel vm, Point p)
    {
        mode = Mode.None;
        dragging = false;
        start = p;
        var additive = (EditorInput.Modifiers & (KeyModifiers.Shift | KeyModifiers.Control)) != 0;

        if (vm.SelectedObjects is [var single])
        {
            if (single is MagnifierObject m && HitTesting.SourceHandleAt(m, p, vm.HandleTolerance) is { } sourceHandle)
            {
                Begin(vm, Mode.ResizeSource, m, sourceHandle);
                return;
            }
            if (HitTesting.HandleAt(single, p, vm.HandleTolerance, vm.HandleRotateOffset) is { } grip)
            {
                Begin(vm, Mode.Resize, single, grip);
                return;
            }
        }

        var hit = HitTesting.Topmost(vm.Document, p, vm.HitTolerance);
        if (hit is TextObject or CalloutObject && IsDoubleClick(hit.Id, p, vm.ViewScale))
        {
            lastPressId = null;
            vm.Select([hit.Id]);
            if (vm.RequestTextEdit(hit.Id, isNew: false)) return;
        }
        lastPressTick = Environment.TickCount64;
        lastPressId = hit?.Id;
        lastPressPoint = p;

        if (hit is not null)
        {
            if (additive)
            {
                vm.ToggleSelection(hit.Id);
                if (!vm.IsSelected(hit.Id)) return;
            }
            else if (!vm.IsSelected(hit.Id))
            {
                vm.Select([hit.Id]);
            }
            Begin(vm, Mode.Move, null, Handle.None);
            return;
        }

        if (!additive) vm.ClearSelection();
        bandBase = additive ? vm.SelectedIds.ToHashSet() : [];
        mode = Mode.Band;
    }

    public override void OnDrag(EditorViewModel vm, Point p)
    {
        switch (mode)
        {
            case Mode.Move:
                if (!dragging)
                {
                    if (DragGeometry.Distance(p, start) * vm.ViewScale < DragStartPixels) return;
                    dragging = true;
                }
                // where the selection's corner should be: as far from its start as the pointer is, on the grid if snapping
                var wanted = vm.Grid.PointForTool(new Point(moveOrigin.X + p.X - start.X, moveOrigin.Y + p.Y - start.Y), true, EditorInput.Modifiers);
                var dx = wanted.X - moveOrigin.X - movedX;
                var dy = wanted.Y - moveOrigin.Y - movedY;
                if (dx == 0 && dy == 0) return;
                movedX += dx;
                movedY += dy;
                vm.Mutate(d =>
                {
                    var ids = vm.SelectedIds.ToHashSet();
                    foreach (var o in d.Objects.Where(o => ids.Contains(o.Id))) o.Translate(dx, dy);
                });
                break;

            case Mode.Resize when target is not null:
                vm.Mutate(_ =>
                {
                    // the dragged edge lands on the grid; turning, a turned object and a step's size do not
                    var snaps = handle != Handle.Rotate && target is not StepObject && HitTesting.RotationOf(target) == 0;
                    ObjectResize.Apply(target, handle, vm.Grid.PointForTool(p, snaps, EditorInput.Modifiers));
                    if (handle == Handle.Rotate && (EditorInput.Modifiers & KeyModifiers.Shift) != 0)
                        target.RotationDegrees = Math.Round(target.RotationDegrees / RotateSnapDegrees) * RotateSnapDegrees;
                });
                break;

            case Mode.ResizeSource when target is MagnifierObject m:
                vm.Mutate(_ => ObjectResize.ApplySource(m, handle, vm.Grid.PointForTool(p, true, EditorInput.Modifiers)));
                break;

            case Mode.Band:
                var band = new Rect(Math.Min(start.X, p.X), Math.Min(start.Y, p.Y), Math.Abs(p.X - start.X), Math.Abs(p.Y - start.Y));
                vm.RubberBand = band;
                var inside = vm.Document.Objects.Where(o => Intersects(HitTesting.BoundsOf(o), band)).Select(o => o.Id);
                vm.Select(bandBase.Concat(inside));
                break;
        }
    }

    public override void OnRelease(EditorViewModel vm, Point p)
    {
        if (mode is Mode.Move or Mode.Resize or Mode.ResizeSource) vm.EndGesture();
        if (mode == Mode.Band) vm.RubberBand = null;
        mode = Mode.None;
        target = null;
    }

    /// <summary>Esc during a move, resize or rotate: everything goes back to how it was, without an undo step.</summary>
    public override void OnCancel(EditorViewModel vm)
    {
        if (mode is Mode.Move or Mode.Resize or Mode.ResizeSource) vm.CancelGesture();
        if (mode == Mode.Band) vm.RubberBand = null;
        mode = Mode.None;
        target = null;
    }

    private bool IsDoubleClick(string id, Point p, double zoom) =>
        lastPressId == id
        && Environment.TickCount64 - lastPressTick <= DoubleClick.Milliseconds
        && DragGeometry.Distance(p, lastPressPoint) * zoom <= DoubleClick.Pixels;

    private void Begin(EditorViewModel vm, Mode newMode, AnnotationObject? obj, Handle grip)
    {
        mode = newMode;
        target = obj;
        handle = grip;
        if (newMode == Mode.Move) (moveOrigin, movedX, movedY) = (CornerOf(vm.SelectedObjects), 0, 0);
        vm.BeginGesture();
    }


    /// <summary>
    /// The point of a selection that snaps to the grid: the upper left corner of the objects' frames (without stroke width
    /// or arrow heads); a step number counts with its centre, where it was placed.
    /// </summary>
    private static Point CornerOf(IEnumerable<AnnotationObject> objects)
    {
        var corners = objects.Select(o => o is StepObject s ? s.At : TopLeft(HitTesting.FrameOf(o))).ToList();
        return corners.Count == 0 ? default : new Point(corners.Min(c => c.X), corners.Min(c => c.Y));

        static Point TopLeft(Rect frame) => new(frame.X, frame.Y);
    }

    private static bool Intersects(Rect a, Rect b) =>
        a.X <= b.X + b.W && b.X <= a.X + a.W && a.Y <= b.Y + b.H && b.Y <= a.Y + a.H;
}
