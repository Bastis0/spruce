using Spruce.Core.Settings;

namespace Spruce.Linux.Settings;

/// <summary>The global shortcuts as the settings window sees them: the desktop assigns the keys.</summary>
public interface IGlobalKeys
{
    /// <summary>False when not running from an AppImage: there is nothing the desktop file could point at.</summary>
    bool CanSetUp { get; }

    bool Installed { get; }

    /// <summary>The key the desktop reports ("" when it assigned none), null when the action is not set up.</summary>
    string? TriggerOf(HotkeyAction action);

    /// <summary>Asks the desktop again: the keys may have been changed in the system settings.</summary>
    Task RefreshAsync();

    Task SetUpAsync();

    Task RemoveAsync();
}
