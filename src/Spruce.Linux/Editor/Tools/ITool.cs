using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>
/// A tool of the editor toolbar. Points are image coordinates (cropped image space), already converted by the canvas.
/// A tool changes the document only through <see cref="EditorViewModel.Mutate"/>; one mouse gesture (press to release)
/// is wrapped in <see cref="EditorViewModel.BeginGesture"/> / <see cref="EditorViewModel.EndGesture"/> so it is one undo step.
/// </summary>
public interface ITool
{
    string Id { get; }
    string Caption { get; }

    /// <summary>Key that activates the tool while no text box has the focus; Key.None for none.</summary>
    Key Shortcut { get; }

    /// <summary>Tooltip of the toolbar button: the caption and its shortcut, e.g. "Pfeil (A)".</summary>
    string ToolTipText { get; }

    /// <summary>Mouse cursor over the picture while this tool is active.</summary>
    StandardCursorType Cursor { get; }

    /// <summary>Icon as path data on a 24 x 24 grid (outline, stroked in the foreground colour).</summary>
    string IconData { get; }

    /// <summary>False for tools that draw nothing (selection); every other tool must build a prototype.</summary>
    bool DrawsObjects { get; }

    /// <summary>True when the points this tool receives snap to the grid (when snapping is on): the shape tools; false for the selection and for strokes that would turn into a staircase (freehand, marker).</summary>
    bool SnapsToGrid { get; }

    /// <summary>
    /// A press at this (unsnapped) point takes hold of a grip instead of drawing: the canvas then leaves the whole gesture
    /// unsnapped, as with the selection tool - a snapped point could miss the small grip.
    /// </summary>
    bool GrabsGrip(EditorViewModel vm, Point p);

    /// <summary>Builds the object whose properties the tool remembers; the next object is a copy of it. Null only when <see cref="DrawsObjects"/> is false.</summary>
    AnnotationObject? CreatePrototype(DefaultSeed seed);

    /// <summary>The property bar offers "Beginnen bei" while this tool is active.</summary>
    bool ShowsNumbering { get; }

    /// <summary>The colour and stroke width last set for this tool are remembered in the settings for the next start.</summary>
    bool PersistsColorToSettings { get; }

    void OnPress(EditorViewModel vm, Point p);
    void OnDrag(EditorViewModel vm, Point p);
    void OnRelease(EditorViewModel vm, Point p);

    /// <summary>Esc during a drag: abandon the gesture without leaving an undo step.</summary>
    void OnCancel(EditorViewModel vm);
}
