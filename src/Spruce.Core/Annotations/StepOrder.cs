namespace Spruce.Core.Annotations;

/// <summary>
/// Changing the order of the numbered steps ("in der Folge", spec 6.3). Numbers come from the order of the
/// <see cref="StepObject"/>s in the document (<see cref="StepNumbering"/>); moving a step reorders only the steps among
/// themselves: they trade places in the slots the steps occupy, every other object stays where it is. Callers change the
/// document through the edit session (one undo step per call).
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

    /// <summary>Moves the step to the position that shows <paramref name="number"/> (clamped to the first and last step). False when nothing changed.</summary>
    public static bool MoveToNumber(AnnotationDocument doc, string id, int number)
    {
        var steps = Steps(doc);
        var at = steps.FindIndex(s => s.Id == id);
        if (at < 0) return false;
        return MoveToIndex(doc, steps, at, Math.Clamp(number - doc.NumberingStart, 0, steps.Count - 1));
    }

    /// <summary>The number a step shows; null when <paramref name="id"/> is no step of the document.</summary>
    public static int? NumberOf(AnnotationDocument doc, string id)
    {
        var at = Steps(doc).FindIndex(s => s.Id == id);
        return at < 0 ? null : doc.NumberingStart + at;
    }

    private static List<StepObject> Steps(AnnotationDocument doc) => doc.Objects.OfType<StepObject>().ToList();

    private static bool MoveToIndex(AnnotationDocument doc, List<StepObject> steps, int from, int to)
    {
        if (to < 0 || to >= steps.Count || to == from) return false;
        var slots = doc.Objects.Select((o, i) => (o, i)).Where(x => x.o is StepObject).Select(x => x.i).ToList();
        var moved = steps[from];
        steps.RemoveAt(from);
        steps.Insert(to, moved);
        for (var k = 0; k < slots.Count; k++) doc.Objects[slots[k]] = steps[k];
        return true;
    }
}
