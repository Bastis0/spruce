namespace Spruce.Core.Settings;

/// <summary>The eight hotkey settings addressed by <see cref="HotkeyAction"/>: labels, access, conflicts and status texts.</summary>
public static class HotkeyBindings
{
    public static string Label(HotkeyAction action) => action switch
    {
        HotkeyAction.CaptureQuick => "Bereich aufnehmen",
        HotkeyAction.CaptureEdit => "Bereich aufnehmen mit Editor",
        HotkeyAction.CaptureActiveWindow => "Aktives Fenster",
        HotkeyAction.CaptureFullScreen => "Ganzer Bildschirm",
        HotkeyAction.CaptureLastRegion => "Letzten Bereich erneut",
        HotkeyAction.CaptureDelayed => "Verzögerte Aufnahme",
        HotkeyAction.ColorPicker => "Farbe aufnehmen",
        HotkeyAction.OpenWorkspace => "Arbeitsbereich öffnen",
        _ => action.ToString(),
    };

    public static Hotkey Get(AppSettings settings, HotkeyAction action) => action switch
    {
        HotkeyAction.CaptureQuick => settings.CaptureQuick,
        HotkeyAction.CaptureEdit => settings.CaptureEdit,
        HotkeyAction.CaptureActiveWindow => settings.CaptureActiveWindow,
        HotkeyAction.CaptureFullScreen => settings.CaptureFullScreen,
        HotkeyAction.CaptureLastRegion => settings.CaptureLastRegion,
        HotkeyAction.CaptureDelayed => settings.CaptureDelayed,
        HotkeyAction.ColorPicker => settings.ColorPicker,
        HotkeyAction.OpenWorkspace => settings.OpenWorkspace,
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    public static void Set(AppSettings settings, HotkeyAction action, Hotkey hotkey)
    {
        switch (action)
        {
            case HotkeyAction.CaptureQuick: settings.CaptureQuick = hotkey; break;
            case HotkeyAction.CaptureEdit: settings.CaptureEdit = hotkey; break;
            case HotkeyAction.CaptureActiveWindow: settings.CaptureActiveWindow = hotkey; break;
            case HotkeyAction.CaptureFullScreen: settings.CaptureFullScreen = hotkey; break;
            case HotkeyAction.CaptureLastRegion: settings.CaptureLastRegion = hotkey; break;
            case HotkeyAction.CaptureDelayed: settings.CaptureDelayed = hotkey; break;
            case HotkeyAction.ColorPicker: settings.ColorPicker = hotkey; break;
            case HotkeyAction.OpenWorkspace: settings.OpenWorkspace = hotkey; break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    /// <summary>The other Spruce action that already uses <paramref name="candidate"/>; null when it is free (or unassigned).</summary>
    public static HotkeyAction? FindConflict(AppSettings settings, HotkeyAction action, Hotkey candidate)
    {
        if (candidate.IsNone) return null;
        foreach (var other in Enum.GetValues<HotkeyAction>())
        {
            if (other != action && Get(settings, other) == candidate) return other;
        }
        return null;
    }

    /// <summary>
    /// The other action that currently runs on <paramref name="candidate"/> as its silent fallback (e.g. Ctrl+Shift+S for the quick
    /// capture while Print is taken); null when none does. Such a combination is registered by Spruce itself, so it cannot be given away.
    /// </summary>
    public static HotkeyAction? FindActiveFallbackHolder(
        IReadOnlyDictionary<HotkeyAction, Hotkey> effective,
        IReadOnlyDictionary<HotkeyAction, bool> usedFallback,
        HotkeyAction action,
        Hotkey candidate)
    {
        if (candidate.IsNone) return null;
        foreach (var other in Enum.GetValues<HotkeyAction>())
        {
            if (other == action) continue;
            if (usedFallback.TryGetValue(other, out var fallback) && fallback
                && effective.TryGetValue(other, out var hotkey) && hotkey == candidate)
                return other;
        }
        return null;
    }

    /// <summary>
    /// What to tell the user about one hotkey after registration: null when it works (or is unassigned), otherwise that another
    /// program holds it and, where Spruce fell back silently, which combination is active instead.
    /// </summary>
    public static string? StatusText(Hotkey wanted, Hotkey effective, bool usedFallback)
    {
        if (wanted.IsNone || effective == wanted) return null;
        const string taken = "von einem anderen Programm belegt";
        return usedFallback && !effective.IsNone
            ? $"{taken}; aktiv ist stattdessen: {effective.ToDisplayString()}"
            : taken;
    }
}
