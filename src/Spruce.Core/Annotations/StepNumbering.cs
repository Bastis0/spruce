namespace Spruce.Core.Annotations;

/// <summary>
/// Step numbers are derived from the order of <see cref="StepObject"/>s in the document,
/// never stored, so deleting or inserting a step renumbers the rest automatically.
/// </summary>
public static class StepNumbering
{
    /// <summary>Maps <see cref="AnnotationObject.Id"/> of each step to its displayed number.</summary>
    public static IReadOnlyDictionary<string, int> Assign(AnnotationDocument doc)
    {
        var numbers = new Dictionary<string, int>();
        var next = doc.NumberingStart;
        foreach (var step in doc.Objects.OfType<StepObject>())
            numbers[step.Id] = next++;
        return numbers;
    }
}
