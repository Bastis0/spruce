using System.Collections.Generic;
using Spruce.Core.Settings;

namespace Spruce.App.Hotkeys;

/// <summary>What the settings window needs from the hotkey service (and what a fake provides in tests and the render check).</summary>
public interface IHotkeyHost
{
    IReadOnlyDictionary<HotkeyAction, Hotkey> Effective { get; }

    IReadOnlyDictionary<HotkeyAction, bool> UsedFallback { get; }

    /// <summary>Registers the hotkeys of <paramref name="settings"/> afresh (with the silent fallbacks).</summary>
    void Reregister(AppSettings settings);

    /// <summary>Releases every registration so a key press can be recorded instead of triggering a capture. Pair with <see cref="Resume"/>.</summary>
    void Suspend();

    /// <summary>Registers the hotkeys again after <see cref="Suspend"/>.</summary>
    void Resume();
}
