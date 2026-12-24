namespace Spruce.Core.Storage;

/// <summary>
/// Pure path composition for everything Spruce stores next to the exe.
/// Touches the disk only in <see cref="EnsureWorkspace"/>.
/// </summary>
public sealed class PathLayout
{
    private const string SidecarDirName = ".spruce";
    private const string ThumbsDirName = ".thumbs";

    public PathLayout(string exeDirectory)
    {
        DataRoot = Path.Combine(exeDirectory, "SpruceData");
        SettingsFile = Path.Combine(DataRoot, "settings.json");
        ToolDefaultsFile = Path.Combine(DataRoot, "tool-defaults.json");
        WorkspacesRoot = Path.Combine(DataRoot, "Workspaces");
    }

    public string DataRoot { get; }
    public string SettingsFile { get; }

    /// <summary>The last used properties of every editor tool (see ToolDefaultsStore).</summary>
    public string ToolDefaultsFile { get; }
    public string WorkspacesRoot { get; }

    public string WorkspaceDir(string workspace) => Path.Combine(WorkspacesRoot, workspace);

    /// <summary>The hidden folder with the originals (.src.png) and the annotation documents (.json).</summary>
    public string SidecarDir(string workspace) => Path.Combine(WorkspaceDir(workspace), SidecarDirName);

    /// <summary>The hidden folder with the thumbnail cache.</summary>
    public string ThumbsDir(string workspace) => Path.Combine(WorkspaceDir(workspace), ThumbsDirName);

    public string ImagePath(string workspace, string id) =>
        Path.Combine(WorkspaceDir(workspace), id + ".png");

    public string SidecarPath(string workspace, string id) =>
        Path.Combine(WorkspaceDir(workspace), SidecarDirName, id + ".json");

    public string OriginalPath(string workspace, string id) =>
        Path.Combine(WorkspaceDir(workspace), SidecarDirName, id + ".src.png");

    public string ThumbPath(string workspace, string id) =>
        Path.Combine(WorkspaceDir(workspace), ThumbsDirName, id + ".jpg");

    public void EnsureWorkspace(string workspace)
    {
        var dir = WorkspaceDir(workspace);
        Directory.CreateDirectory(dir);
        foreach (var hidden in new[] { SidecarDirName, ThumbsDirName })
        {
            var path = Path.Combine(dir, hidden);
            Directory.CreateDirectory(path);
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
        }
    }
}
