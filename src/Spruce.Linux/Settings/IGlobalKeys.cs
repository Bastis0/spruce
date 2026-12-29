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

    /// <summary>Whether a key can be set from Spruce's own window (KDE); elsewhere only the desktop's window can.</summary>
    bool CanEdit { get; }

    /// <summary>Sets a key (see <see cref="Platform.QtKeys"/>, 0 removes it). Null when done, else what to tell the user.</summary>
    Task<string?> AssignAsync(HotkeyAction action, int key);

    /// <summary>While a key field waits: Spruce's own shortcuts report their key here instead of acting. Null ends it.</summary>
    void Record(Action<int>? receiver);
}
