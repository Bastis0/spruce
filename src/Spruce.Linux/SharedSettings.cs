using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.Linux;

/// <summary>
/// The one copy of the settings in the running program (as <c>AppServices</c> on Windows): everyone changes this object and
/// saves it, so nobody overwrites another part's change. Read on first use; a change by hand to settings.json counts after a restart.
/// </summary>
public sealed class SharedSettings(SettingsStore store)
{
    private AppSettings? current;

    public AppSettings Current => current ??= store.Load();

    public void Save() => store.Save(Current);

    /// <summary>
    /// At start, as <c>AppServices</c> does on Windows: a workspace renamed or removed while Spruce was closed must not be
    /// silently created again, so the default takes its place.
    /// </summary>
    public void EnsureActiveWorkspace(PathLayout layout)
    {
        layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
        var configured = Current.ActiveWorkspace;
        var names = WorkspaceRegistry.List(layout).Where(n => !n.StartsWith('.')).ToList();
        var active = names.FirstOrDefault(n => n == configured)
            ?? names.FirstOrDefault(n => n.Equals(configured, StringComparison.OrdinalIgnoreCase))
            ?? WorkspaceRegistry.DefaultWorkspace;
        if (active == configured) return;
        Current.ActiveWorkspace = active;
        Save();
    }
}
