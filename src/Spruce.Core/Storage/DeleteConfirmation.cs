namespace Spruce.Core.Storage;

/// <summary>
/// Two-step delete: <see cref="Ask"/> only remembers what would be deleted; ids come out of <see cref="Confirm"/>
/// exactly once, and only after an Ask. Nothing is ever deleted without that explicit second step.
/// </summary>
public sealed class DeleteConfirmation(StringComparer? sameId = null)
{
    private List<string> pending = [];

    public bool IsPending => pending.Count > 0;

    public string Question => $"{pending.Count} {(pending.Count == 1 ? "Aufnahme" : "Aufnahmen")} in den Papierkorb verschieben?";

    /// <summary>Starts a confirmation for the given ids; with none, nothing becomes pending.</summary>
    public void Ask(IEnumerable<string> ids) => pending = ids.Distinct(sameId ?? StringComparer.OrdinalIgnoreCase).ToList();

    public void Cancel() => pending = [];

    /// <summary>The ids to delete (empty when nothing was asked); afterwards nothing is pending.</summary>
    public IReadOnlyList<string> Confirm()
    {
        var ids = pending;
        pending = [];
        return ids;
    }
}
