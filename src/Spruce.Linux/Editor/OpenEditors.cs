namespace Spruce.Linux.Editor;

/// <summary>An open editor window, as far as opening and leaving the program care about it.</summary>
public interface IEditorHandle
{
    bool IsDirty { get; }

    /// <summary>Half-typed input counts as a change: push it into the model before asking.</summary>
    void FlushInput();

    void Bring();

    /// <summary>Shows the inline question "Änderungen speichern?".</summary>
    void AskToSave();

    /// <summary>Saves without asking (the program is told to end).</summary>
    void SaveNow();

    /// <summary>Calls back once the window is gone.</summary>
    void WhenClosed(Action action);
}

/// <summary>One editor per capture: a second request brings the open one, and nothing unsaved is lost on the way out.</summary>
public sealed class OpenEditors
{
    private readonly Dictionary<string, IEditorHandle> open = new(StringComparer.Ordinal);

    public int Count => open.Count;

    public bool IsOpen(string workspace, string id) => open.ContainsKey(workspace + "\n" + id);

    /// <summary>True when a window was made; false when the open one was brought to the front.</summary>
    public bool Open(string workspace, string id, Func<IEditorHandle> create)
    {
        var key = workspace + "\n" + id;
        if (open.TryGetValue(key, out var existing))
        {
            existing.Bring();
            return false;
        }
        var made = create();
        open[key] = made;
        made.WhenClosed(() => open.Remove(key));
        return true;
    }

    /// <summary>False when an editor holds unsaved changes: the first such window is in front with its question showing.</summary>
    public bool MayExit()
    {
        var all = open.Values.ToList();
        foreach (var editor in all) editor.FlushInput();
        if (all.FirstOrDefault(e => e.IsDirty) is not { } dirty) return true;
        dirty.Bring();
        dirty.AskToSave();
        return false;
    }

    public void SaveAll()
    {
        foreach (var editor in open.Values.ToList())
        {
            editor.FlushInput();
            if (editor.IsDirty) editor.SaveNow();
        }
    }
}
