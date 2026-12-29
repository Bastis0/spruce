using Spruce.Core.Settings;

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
}
