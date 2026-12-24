namespace Spruce.Core.Storage;

/// <summary>
/// "Speichern unter" must never overwrite Spruce's own files. Pure path check, no disk access: a target is refused when it
/// resolves (case-insensitively) to the capture's PNG, original, sidecar or thumbnail, to the settings file, or lies inside
/// the hidden .spruce / .thumbs folder of any workspace.
/// </summary>
public static class ExportTargetGuard
{
    private static readonly string[] HiddenFolders = [".spruce", ".thumbs"];

    public static bool IsProtected(PathLayout layout, string workspace, string id, string target)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (string.IsNullOrWhiteSpace(target)) return true;
        var full = Path.GetFullPath(target);

        string[] own =
        [
            layout.ImagePath(workspace, id), layout.OriginalPath(workspace, id), layout.SidecarPath(workspace, id),
            layout.ThumbPath(workspace, id), layout.SettingsFile,
        ];
        if (own.Any(p => string.Equals(Path.GetFullPath(p), full, StringComparison.OrdinalIgnoreCase))) return true;

        var root = Path.GetFullPath(layout.WorkspacesRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
        var parts = full[root.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        // parts: workspace, folder, ...  (the folder must have something below it to be "inside")
        return parts.Length >= 3 && HiddenFolders.Contains(parts[1], StringComparer.OrdinalIgnoreCase);
    }
}
