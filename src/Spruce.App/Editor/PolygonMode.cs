using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using static Spruce.App.Editor.Freezables;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.App.Editor;

/// <summary>
/// A polygon in progress. Every click adds a corner (Shift: the segment snaps to 15 degree steps, Ctrl: horizontal or vertical); a live segment follows the
/// pointer. A double-click, Enter or a click on the first corner (within <see cref="CloseDistancePixels"/> screen pixels) closes
/// and commits; Esc throws the polygon away without an undo step; Backspace removes the last corner. With fewer than three
/// corners closing is refused (status message) and the polygon stays in progress. The corners live in this mode, not in the
/// document, until the commit: one undo step, the object is selected. Save, copy and Übernehmen close it first
/// (<see cref="EditorViewModel"/>).
/// </summary>
public sealed class PolygonMode : ICanvasMode
{
    public const double CloseDistancePixels = 8;
    public const int MinCorners = 3;
    public const string TooFewCornersMessage = "Ein Polygon braucht mindestens drei Ecken – weitere Ecken setzen oder mit Esc verwerfen.";

    private static readonly Brush HaloBrush = Frozen(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)));
    private static readonly Brush AccentBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1F, 0x5C, 0x3A)));
    private static readonly Pen CornerPen = FrozenPen(AccentBrush, 1.5);

    private readonly EditorViewModel vm;
    private readonly string toolId;
    private readonly List<CorePoint> corners = [];
    private readonly Action<CorePoint>? closedByClick;
    private CorePoint? hover;
    private bool finished;

    /// <param name="closedByClick">Told where a click on the first corner closed the polygon (the second press of a double-click there must not start a new one).</param>
    public PolygonMode(EditorViewModel viewModel, string toolId, CorePoint first, Action<CorePoint>? closedByClick = null)
    {
        vm = viewModel;
        this.toolId = toolId;
        this.closedByClick = closedByClick;
        corners.Add(first);
        hover = first;
    }

    /// <summary>The corners placed so far (a copy).</summary>
    public IReadOnlyList<CorePoint> Corners => corners.ToList();

    public Cursor Cursor => Cursors.Cross;

    public bool SnapsToGrid => true;

    // ---- mouse ------------------------------------------------------------------------------------------

    public void OnPress(CorePoint p)
    {
        if (finished) return;
        if (IsOnFirstCorner(p))
        {
            // three corners or more: a click on the first one closes; with fewer there is no polygon to close yet
            if (corners.Count >= MinCorners && Commit()) closedByClick?.Invoke(p);
            return;
        }
        var next = Snap(p);
        if (DragGeometry.Distance(corners[^1], next) < DragGeometry.MinExtent) return; // same spot twice: no zero-length edge
        corners.Add(next);
        hover = next;
        vm.RedrawOverlay();
    }

    /// <summary>The second press of a double-click: closes the polygon (the first press already placed the corner).</summary>
    public void OnDoubleClick(CorePoint p) => Commit();

    public void OnMove(CorePoint p)
    {
        if (finished) return;
        hover = Snap(p);
        vm.RedrawOverlay();
    }

    public void OnRelease(CorePoint p) { }

    // ---- keys -------------------------------------------------------------------------------------------

    public bool OnKeyDown(Key key, ModifierKeys modifiers)
    {
        switch (key)
        {
            case Key.Enter or Key.Return:
                Commit();
                return true;
            case Key.Escape:
                Cancel();
                return true;
            case Key.Back:
                RemoveLastCorner();
                return true;
            default:
                return false;
        }
    }

    public void RemoveLastCorner()
    {
        if (finished || corners.Count == 0) return;
        corners.RemoveAt(corners.Count - 1);
        if (corners.Count == 0)
        {
            Finish();
            return;
        }
        hover = corners[^1];
        vm.RedrawOverlay();
    }

    // ---- end --------------------------------------------------------------------------------------------

    /// <summary>
    /// Closes the polygon: one closed freehand object as one undo step, selected. With fewer than three corners nothing is
    /// created, the polygon stays in progress and the status line says why; the result is then false.
    /// </summary>
    public bool Commit()
    {
        if (finished) return false;
        if (corners.Count < MinCorners)
        {
            vm.StatusMessage = TooFewCornersMessage;
            return false;
        }
        var points = corners.ToList();
        Finish();
        var polygon = (FreehandObject)vm.CreateObject(toolId);
        polygon.Points.AddRange(points);
        polygon.Closed = true;
        vm.BeginGesture();
        if (!vm.Mutate(d => d.Objects.Add(polygon)))
        {
            vm.EndGesture(); // read-only document
            return true;
        }
        vm.Select([polygon.Id]);
        vm.EndGesture();
        return true;
    }

    /// <summary>Throws the polygon in progress away; the document is untouched, so there is no undo step.</summary>
    public void Cancel() => Finish();

    private void Finish()
    {
        if (finished) return;
        finished = true;
        vm.EndCanvasMode(this);
    }

    // ---- helpers ----------------------------------------------------------------------------------------

    private bool IsOnFirstCorner(CorePoint p) => DragGeometry.Distance(corners[0], p) * vm.ViewScale <= CloseDistancePixels;

    /// <summary>The next corner: Ctrl locks the segment horizontal or vertical, Shift to 15 degree steps (Ctrl wins). The point arrives grid-snapped already.</summary>
    private CorePoint Snap(CorePoint p) => corners.Count == 0 ? p : DragGeometry.EndPoint(corners[^1], p, EditorInput.LineConstraint);

    // ---- overlay ----------------------------------------------------------------------------------------

    public void Draw(DrawingContext dc, CanvasDrawContext context)
    {
        var prototype = vm.Defaults.Prototype(toolId);
        var color = prototype is null ? Color.FromRgb(0x1F, 0x5C, 0x3A) : (Color)ColorConverter.ConvertFromString(prototype.Color);
        var thickness = Math.Max(1, (prototype?.Width ?? 4) * context.Scale);
        var pen = new Pen(new SolidColorBrush(color), thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        var view = corners.Select(context.ToView).ToList();
        for (var i = 1; i < view.Count; i++) dc.DrawLine(pen, view[i - 1], view[i]);
        if (hover is { } h && view.Count > 0)
        {
            var live = context.ToView(h);
            dc.DrawLine(pen, view[^1], live);
            if (corners.Count >= MinCorners)
                dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(110, color.R, color.G, color.B)), Math.Max(1, thickness / 2)), live, view[0]);
        }

        // corners as small discs, the first one larger: that is where a click closes the polygon
        for (var i = 0; i < view.Count; i++)
        {
            var size = i == 0 ? CloseDistancePixels : 3.5;
            dc.DrawEllipse(i == 0 ? HaloBrush : Brushes.White, CornerPen, view[i], size, size);
        }
    }
}
