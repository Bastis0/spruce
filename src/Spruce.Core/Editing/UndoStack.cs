using Spruce.Core.Annotations;

namespace Spruce.Core.Editing;

/// <summary>
/// Undo/redo over complete copies of the document (made through the JSON round trip, which is simple and safe at this
/// document size). <see cref="Push"/> takes the state BEFORE a change.
/// </summary>
public sealed class UndoStack
{
    public const int MaxDepth = 50;

    private readonly List<AnnotationDocument> undo = new();
    private readonly List<AnnotationDocument> redo = new();

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    /// <summary>Remembers <paramref name="snapshot"/> (copied) as the state to return to and drops the redo branch.</summary>
    public void Push(AnnotationDocument snapshot)
    {
        undo.Add(Copy(snapshot));
        redo.Clear();
        Trim(undo);
    }

    /// <summary>Returns the previous state; <paramref name="current"/> becomes redoable.</summary>
    public AnnotationDocument Undo(AnnotationDocument current)
    {
        if (!CanUndo) throw new InvalidOperationException("Es gibt nichts rückgängig zu machen.");
        redo.Add(Copy(current));
        return Take(undo);
    }

    /// <summary>Returns the state that was undone; <paramref name="current"/> becomes undoable again.</summary>
    public AnnotationDocument Redo(AnnotationDocument current)
    {
        if (!CanRedo) throw new InvalidOperationException("Es gibt nichts wiederherzustellen.");
        undo.Add(Copy(current));
        Trim(undo);
        return Take(redo);
    }

    /// <summary>
    /// Takes back the newest <see cref="Push"/> without making anything redoable (an aborted gesture). Returns that
    /// snapshot, or null when there is none.
    /// </summary>
    public AnnotationDocument? Discard() => undo.Count == 0 ? null : Take(undo);

    /// <summary>The current redo branch, to be put back by <see cref="RestoreRedo"/> after an aborted gesture.</summary>
    public IReadOnlyList<AnnotationDocument> RedoSnapshot() => redo.ToList();

    public void RestoreRedo(IReadOnlyList<AnnotationDocument> snapshot)
    {
        redo.Clear();
        redo.AddRange(snapshot);
    }

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
    }

    private static AnnotationDocument Take(List<AnnotationDocument> list)
    {
        var last = list[^1];
        list.RemoveAt(list.Count - 1);
        return last;
    }

    private static void Trim(List<AnnotationDocument> list)
    {
        if (list.Count > MaxDepth) list.RemoveRange(0, list.Count - MaxDepth);
    }

    private static AnnotationDocument Copy(AnnotationDocument doc) =>
        AnnotationJson.Deserialize(AnnotationJson.Serialize(doc));
}
