namespace Spruce.Core.Annotations;

/// <summary>
/// Changing the order of the numbered steps ("in der Folge", spec 6.3). Numbers come from the order of the
/// <see cref="StepObject"/>s in the document (<see cref="StepNumbering"/>); moving a step reorders only the steps among
/// themselves: they trade places in the slots the steps occupy, every other object stays where it is. Callers change the
/// document through the edit session (one undo step per call). A jump in the count (<see cref="StepObject.ContinueAt"/>)
/// belongs to its place in the sequence, not to the step: reordering and deleting steps leave it there.
/// </summary>
public static class StepOrder
{
    /// <summary>Swaps the step with the previous (<paramref name="delta"/> −1) or next (+1) step. False when there is none or <paramref name="id"/> is no step.</summary>
    public static bool Move(AnnotationDocument doc, string id, int delta)
    {
        var steps = Steps(doc);
        var at = steps.FindIndex(s => s.Id == id);
        return at >= 0 && MoveToIndex(doc, steps, at, at + Math.Sign(delta));
    }

    /// <summary>Whether <see cref="Move"/> would change anything.</summary>
    public static bool CanMove(AnnotationDocument doc, string id, int delta)
    {
        var steps = Steps(doc);
        var at = steps.FindIndex(s => s.Id == id);
        var to = at + Math.Sign(delta);
        return at >= 0 && to != at && to >= 0 && to < steps.Count;
    }

    /// <summary>Moves the step to the position that shows <paramref name="number"/>, or the closest number there is. False when nothing changed.</summary>
    public static bool MoveToNumber(AnnotationDocument doc, string id, int number)
    {
        var steps = Steps(doc);
        var at = steps.FindIndex(s => s.Id == id);
        return at >= 0 && MoveToIndex(doc, steps, at, ClosestIndex(doc, steps, at, number));
    }

    /// <summary>Whether <see cref="MoveToNumber"/> would change anything.</summary>
    public static bool WouldMoveToNumber(AnnotationDocument doc, string id, int number)
    {
        var steps = Steps(doc);
        var at = steps.FindIndex(s => s.Id == id);
        return at >= 0 && ClosestIndex(doc, steps, at, number) != at;
    }

    /// <summary>Runs a change of the object order (layers) and keeps the jumps in the count at their places in the sequence.</summary>
    public static void KeepJumps(AnnotationDocument doc, Action reorder)
    {
        var jumps = Steps(doc).Select(s => s.ContinueAt).ToList();
        reorder();
        foreach (var (step, jump) in Steps(doc).Zip(jumps)) step.ContinueAt = jump;
    }

    /// <summary>Deletes objects; when the step a jump sits on goes, the next remaining step takes the jump over (1, 2, 5, 6 without the 5 is 1, 2, 5).</summary>
    public static void Remove(AnnotationDocument doc, IReadOnlySet<string> ids)
    {
        int? orphan = null;
        foreach (var step in Steps(doc))
        {
            if (ids.Contains(step.Id))
            {
                orphan = step.ContinueAt ?? orphan;
                continue;
            }
            step.ContinueAt ??= orphan;
            orphan = null;
        }
        doc.Objects.RemoveAll(o => ids.Contains(o.Id));
    }

    /// <summary>The number a step shows; null when <paramref name="id"/> is no step of the document.</summary>
    public static int? NumberOf(AnnotationDocument doc, string id) =>
        StepNumbering.Assign(doc).TryGetValue(id, out var number) ? number : null;

    private static List<StepObject> Steps(AnnotationDocument doc) => doc.Objects.OfType<StepObject>().ToList();

    /// <summary>The place whose number is closest to <paramref name="number"/>; of equally close ones the nearest to <paramref name="at"/>.</summary>
    private static int ClosestIndex(AnnotationDocument doc, List<StepObject> steps, int at, int number)
    {
        var numbers = StepNumbering.Assign(doc);
        return Enumerable.Range(0, steps.Count)
            .OrderBy(i => Math.Abs((long)numbers[steps[i].Id] - number))
            .ThenBy(i => Math.Abs(i - at))
            .First();
    }

    private static bool MoveToIndex(AnnotationDocument doc, List<StepObject> steps, int from, int to)
    {
        if (to < 0 || to >= steps.Count || to == from) return false;
        var slots = doc.Objects.Select((o, i) => (o, i)).Where(x => x.o is StepObject).Select(x => x.i).ToList();
        var moved = steps[from];
        steps.RemoveAt(from);
        steps.Insert(to, moved);
        KeepJumps(doc, () =>
        {
            for (var k = 0; k < slots.Count; k++) doc.Objects[slots[k]] = steps[k];
        });
        return true;
    }
}
