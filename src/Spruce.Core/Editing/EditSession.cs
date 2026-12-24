using Spruce.Core.Annotations;

namespace Spruce.Core.Editing;

/// <summary>
/// The UI-free editing state of one document: the single way to change it (<see cref="Mutate"/>), undo/redo, the
/// dirty flag, the read-only guard and the selection. Taking the undo snapshot is always the first thing a change does.
/// </summary>
public sealed class EditSession
{
    public const long CoalesceMilliseconds = 1000;

    private readonly UndoStack undo = new();
    private readonly Func<long> clock;
    private List<string> selectedIds = [];
    private bool inGesture;
    private bool gesturePushed;
    private bool dirtyBeforeGesture;
    private IReadOnlyList<AnnotationDocument> redoBeforeGesture = [];
    private string? lastCoalesceKey;
    private long lastMutationTick;

    public EditSession(AnnotationDocument document, bool isReadOnly, Func<long>? clock = null)
    {
        Document = document;
        IsReadOnly = isReadOnly;
        this.clock = clock ?? (() => Environment.TickCount64);
    }

    public AnnotationDocument Document { get; private set; }
    public bool IsReadOnly { get; }
    public bool IsDirty { get; private set; }
    public bool CanUndo => undo.CanUndo && !IsReadOnly;
    public bool CanRedo => undo.CanRedo && !IsReadOnly;
    public IReadOnlyList<string> SelectedIds => selectedIds;

    /// <summary>
    /// Pushes the undo snapshot, then applies <paramref name="change"/>. Inside a gesture only the first call pushes;
    /// calls with the same <paramref name="coalesceKey"/> within <see cref="CoalesceMilliseconds"/> share one step.
    /// Returns false (and changes nothing) for a read-only document.
    /// </summary>
    public bool Mutate(Action<AnnotationDocument> change, string? coalesceKey = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (IsReadOnly) return false;

        var now = clock();
        var skipSnapshot = inGesture
            ? gesturePushed
            : coalesceKey is not null && coalesceKey == lastCoalesceKey && now - lastMutationTick < CoalesceMilliseconds;
        if (!skipSnapshot) undo.Push(Document);
        if (inGesture) gesturePushed = true;
        lastCoalesceKey = coalesceKey;
        lastMutationTick = now;

        change(Document);
        AfterChange();
        return true;
    }

    /// <summary>Start of a mouse gesture: all mutations until <see cref="EndGesture"/> are one undo step.</summary>
    public void BeginGesture()
    {
        inGesture = true;
        gesturePushed = false;
        dirtyBeforeGesture = IsDirty;
        redoBeforeGesture = undo.RedoSnapshot();
        lastCoalesceKey = null;
    }

    /// <summary>
    /// Aborts the running gesture: the document returns to the state before <see cref="BeginGesture"/>, no undo step and
    /// the redo history is kept, and the dirty flag is what it was. Does nothing outside a gesture.
    /// </summary>
    public void CancelGesture()
    {
        if (!inGesture) return;
        if (gesturePushed && undo.Discard() is { } before)
        {
            Document = before;
            IsDirty = dirtyBeforeGesture;
            undo.RestoreRedo(redoBeforeGesture); // the first change of the gesture had dropped the redo branch
            var existing = Document.Objects.Select(o => o.Id).ToHashSet();
            selectedIds = selectedIds.Where(existing.Contains).ToList();
        }
        inGesture = false;
        gesturePushed = false;
        lastCoalesceKey = null;
    }

    public void EndGesture()
    {
        inGesture = false;
        gesturePushed = false;
    }

    public bool Undo()
    {
        if (!CanUndo) return false;
        Document = undo.Undo(Document);
        lastCoalesceKey = null;
        AfterChange();
        return true;
    }

    public bool Redo()
    {
        if (!CanRedo) return false;
        Document = undo.Redo(Document);
        lastCoalesceKey = null;
        AfterChange();
        return true;
    }

    /// <summary>The current state is on disk.</summary>
    public void MarkSaved() => IsDirty = false;

    // ---- selection --------------------------------------------------------------------------------------

    public bool IsSelected(string id) => selectedIds.Contains(id);

    public IReadOnlyList<AnnotationObject> SelectedObjects
    {
        get
        {
            if (selectedIds.Count == 0) return [];
            var ids = selectedIds.ToHashSet();
            return Document.Objects.Where(o => ids.Contains(o.Id)).ToList();
        }
    }

    /// <summary>Replaces the selection (unknown ids are dropped). Returns whether it changed.</summary>
    public bool Select(IEnumerable<string> ids)
    {
        var existing = Document.Objects.Select(o => o.Id).ToHashSet();
        var next = ids.Where(existing.Contains).Distinct().ToList();
        if (next.SequenceEqual(selectedIds)) return false;
        selectedIds = next;
        lastCoalesceKey = null; // a new selection starts new undo steps
        return true;
    }

    public bool Toggle(string id) =>
        Select(selectedIds.Contains(id) ? selectedIds.Where(s => s != id) : selectedIds.Append(id));

    public bool Clear() => Select([]);

    public bool SelectAll() => Select(Document.Objects.Select(o => o.Id));

    private void AfterChange()
    {
        IsDirty = true;
        var existing = Document.Objects.Select(o => o.Id).ToHashSet();
        if (selectedIds.Any(id => !existing.Contains(id)))
            selectedIds = selectedIds.Where(existing.Contains).ToList();
    }
}
