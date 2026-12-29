using Avalonia.Input;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor.Tools;

/// <summary>Identity (id, caption, shortcut, cursor) shared by all tools.</summary>
public abstract class ToolBase(string id, string caption, Key shortcut, StandardCursorType cursor, string iconData) : ITool
{
    /// <summary>Screen pixels the pointer must travel before a press becomes a drag.</summary>
    public const double DragStartPixels = 3;

    public string Id { get; } = id;
    public string Caption { get; } = caption;
    public Key Shortcut { get; } = shortcut;
    public StandardCursorType Cursor { get; } = cursor;
    public string IconData { get; } = iconData;
    public virtual bool DrawsObjects => true;
    public virtual bool SnapsToGrid => DrawsObjects;
    public virtual bool GrabsGrip(EditorViewModel vm, Point p) => false;
    public virtual bool ShowsNumbering => false;
    public virtual bool PersistsColorToSettings => true;
    public abstract AnnotationObject? CreatePrototype(DefaultSeed seed);
    public string ToolTipText => Shortcut == Key.None ? Caption : $"{Caption} ({Shortcut})";

    protected static bool ShiftHeld => (EditorInput.Modifiers & KeyModifiers.Shift) != 0;

    /// <summary>The drawing aid for the end of a line: Ctrl locks to horizontal/vertical, Shift to 15 degree steps (Ctrl wins).</summary>
    protected static LineConstraint LineConstraint => EditorInput.LineConstraint;

    public abstract void OnPress(EditorViewModel vm, Point p);
    public abstract void OnDrag(EditorViewModel vm, Point p);
    public abstract void OnRelease(EditorViewModel vm, Point p);
    public virtual void OnCancel(EditorViewModel vm) { }
}
