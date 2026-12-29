using Avalonia.Input;
using System;
using Avalonia;
using Avalonia.Media;
using CorePoint = Spruce.Core.Geometry.Point;

namespace Spruce.Linux.Editor;

/// <summary>What a canvas mode needs to paint its overlay: the image-to-view conversion, the scale (DIPs per image pixel, <see cref="EditorViewModel.ViewScale"/>) and the view's state.</summary>
public readonly record struct CanvasDrawContext(Func<CorePoint, Point> ToView, double Scale, Size ViewSize, double PixelsPerDip);

/// <summary>
/// A temporary way of using the canvas that takes over the mouse and the keys from the tools (crop frame, colour picker).
/// At most one is active per editor (<see cref="EditorViewModel.CanvasMode"/>); it ends itself with
/// <see cref="EditorViewModel.EndCanvasMode"/>. Points are image coordinates, like those of <see cref="Tools.ITool"/>.
/// </summary>
public interface ICanvasMode
{
    /// <summary>Mouse cursor over the picture; the canvas asks again after every mouse move.</summary>
    StandardCursorType Cursor { get; }

    /// <summary>True when the canvas shows its eyedropper picture instead of <see cref="Cursor"/>.</summary>
    bool UsesDropperCursor => false;

    /// <summary>True when the points this mode receives snap to the grid (the polygon's corners); crop frame and colour picker work on exact pixels.</summary>
    bool SnapsToGrid => false;

    /// <summary>Paints the overlay on top of the picture (and instead of the selection handles).</summary>
    void Draw(DrawingContext dc, CanvasDrawContext context);

    void OnPress(CorePoint p);

    /// <summary>The second press of a double-click, instead of <see cref="OnPress"/>; modes with no use for it treat it as a press.</summary>
    void OnDoubleClick(CorePoint p) => OnPress(p);

    /// <summary>The pointer moved, with or without the left button down.</summary>
    void OnMove(CorePoint p);

    void OnRelease(CorePoint p);

    /// <summary>Returns true when the key was used. Enter and Esc confirm and cancel where that makes sense.</summary>
    bool OnKeyDown(Key key, KeyModifiers modifiers);

    /// <summary>Leave without changing anything (Esc, another tool, undo, window closing).</summary>
    void Cancel();
}
