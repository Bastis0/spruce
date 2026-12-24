namespace Spruce.Core.Settings;

public enum HotkeyAction
{
    CaptureQuick,
    CaptureEdit,
    CaptureActiveWindow,
    CaptureFullScreen,
    CaptureLastRegion,
    CaptureDelayed,
    ColorPicker,
    OpenWorkspace,
}

/// <summary>Which hotkey ended up registered for each action, and which of those are the silent fallback.</summary>
public sealed record HotkeyPlanResult(
    IReadOnlyDictionary<HotkeyAction, Hotkey> Effective,
    IReadOnlyDictionary<HotkeyAction, bool> UsedFallback);

/// <summary>
/// Pure decision logic behind hotkey registration. Windows 11 usually reserves Print for the Snipping Tool, so the two
/// capture hotkeys have a fixed fallback (spec section 8); every other action simply stays unassigned when it fails.
/// </summary>
public static class HotkeyPlan
{
    public static readonly Hotkey QuickFallback = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'S');
    public static readonly Hotkey EditFallback = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'D');

    public static Hotkey? FallbackFor(HotkeyAction action) => action switch
    {
        HotkeyAction.CaptureQuick => QuickFallback,
        HotkeyAction.CaptureEdit => EditFallback,
        _ => null,
    };

    /// <summary>Tries each requested hotkey (unassigned ones are skipped) and then, where defined, its fallback.</summary>
    public static HotkeyPlanResult Resolve(
        IReadOnlyDictionary<HotkeyAction, Hotkey> requested,
        Func<HotkeyAction, Hotkey, bool> tryRegister)
    {
        var effective = new Dictionary<HotkeyAction, Hotkey>();
        var usedFallback = new Dictionary<HotkeyAction, bool>();

        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            effective[action] = Hotkey.None;
            usedFallback[action] = false;
            if (!requested.TryGetValue(action, out var wanted) || wanted.IsNone) continue;

            if (tryRegister(action, wanted))
            {
                effective[action] = wanted;
            }
            else if (FallbackFor(action) is { } fallback && fallback != wanted && tryRegister(action, fallback))
            {
                effective[action] = fallback;
                usedFallback[action] = true;
            }
        }
        return new HotkeyPlanResult(effective, usedFallback);
    }
}
