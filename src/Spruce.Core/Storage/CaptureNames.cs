namespace Spruce.Core.Storage;

/// <summary>Validation of a new capture name for inline rename.</summary>
public static class CaptureNames
{
    /// <summary>A German message when <paramref name="newId"/> cannot be used, otherwise null. <paramref name="exists"/> tells whether a capture of that name already exists.</summary>
    public static string? Validate(string currentId, string newId, Func<string, bool> exists)
    {
        if (string.Equals(currentId, newId, StringComparison.Ordinal)) return null;
        if (string.IsNullOrWhiteSpace(newId)) return "Der Name darf nicht leer sein.";
        if (!WorkspaceRegistry.IsValidName(newId)) return $"\"{newId}\" ist kein gültiger Dateiname.";
        if (exists(newId)) return $"Es existiert bereits eine Aufnahme mit dem Namen \"{newId}\".";
        return null;
    }
}
