using System;
using System.Collections.Generic;
using Spruce.Core.Settings;

namespace Spruce.App.Hotkeys;

/// <summary>
/// The eight global hotkeys. Failures never reach the user: Print/Ctrl+Print fall back silently (see <see cref="HotkeyPlan"/>)
/// and everything is only written to the log. <see cref="Effective"/> is what the settings window shows.
/// </summary>
public sealed class HotkeyService : IHotkeyHost, IDisposable
{
    private readonly IHotkeyRegistrar registration;
    private Dictionary<HotkeyAction, Hotkey> effective = [];
    private Dictionary<HotkeyAction, bool> usedFallback = [];
    private AppSettings? lastSettings;
    private bool suspended;

    public HotkeyService() : this(new HotkeyRegistration())
    {
    }

    public HotkeyService(IHotkeyRegistrar registrar)
    {
        registration = registrar;
        registration.Pressed += action => Pressed?.Invoke(action);
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            effective[action] = Hotkey.None;
            usedFallback[action] = false;
        }
    }

    /// <summary>Raised on the UI thread from the window procedure; handlers should defer any real work.</summary>
    public event Action<HotkeyAction>? Pressed;

    /// <summary>The hotkey actually registered per action, <see cref="Hotkey.None"/> when none could be.</summary>
    public IReadOnlyDictionary<HotkeyAction, Hotkey> Effective => effective;

    public IReadOnlyDictionary<HotkeyAction, bool> UsedFallback => usedFallback;

    /// <summary>Registers one hotkey exactly as given (no fallback) and records it in <see cref="Effective"/>.</summary>
    public bool TryRegister(HotkeyAction action, Hotkey hotkey)
    {
        if (registration.TryRegister(action, hotkey, out var error))
        {
            effective[action] = hotkey;
            usedFallback[action] = false;
            return true;
        }
        effective[action] = Hotkey.None;
        usedFallback[action] = false;
        AppLog.Write($"Hotkey {action} = {hotkey.ToStorageString()} could not be registered (Win32 error {error}).");
        return false;
    }

    /// <summary>Drops all registrations and registers the hotkeys of <paramref name="settings"/> afresh, with the silent fallbacks.</summary>
    public void Reregister(AppSettings settings)
    {
        lastSettings = settings;
        registration.UnregisterAll();
        if (suspended) return; // Resume() registers them
        var requested = new Dictionary<HotkeyAction, Hotkey>
        {
            [HotkeyAction.CaptureQuick] = settings.CaptureQuick,
            [HotkeyAction.CaptureEdit] = settings.CaptureEdit,
            [HotkeyAction.CaptureActiveWindow] = settings.CaptureActiveWindow,
            [HotkeyAction.CaptureFullScreen] = settings.CaptureFullScreen,
            [HotkeyAction.CaptureLastRegion] = settings.CaptureLastRegion,
            [HotkeyAction.CaptureDelayed] = settings.CaptureDelayed,
            [HotkeyAction.ColorPicker] = settings.ColorPicker,
            [HotkeyAction.OpenWorkspace] = settings.OpenWorkspace,
        };

        var plan = HotkeyPlan.Resolve(requested, TryRegister);
        effective = new Dictionary<HotkeyAction, Hotkey>(plan.Effective);
        usedFallback = new Dictionary<HotkeyAction, bool>(plan.UsedFallback);

        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            var wanted = requested[action];
            if (wanted.IsNone) continue;
            if (usedFallback[action]) AppLog.Write($"Hotkey {action}: {wanted.ToStorageString()} is taken, using fallback {effective[action].ToStorageString()}.");
            else if (effective[action].IsNone) AppLog.Write($"Hotkey {action}: {wanted.ToStorageString()} is taken and no fallback worked; unassigned.");
        }
    }

    /// <summary>Drops all registrations while a hotkey is being recorded; <see cref="Effective"/> keeps its last values. Idempotent.</summary>
    public void Suspend()
    {
        if (suspended) return;
        suspended = true;
        registration.UnregisterAll();
    }

    /// <summary>Registers the hotkeys again. Idempotent.</summary>
    public void Resume()
    {
        if (!suspended) return;
        suspended = false;
        if (lastSettings is { } settings) Reregister(settings);
    }

    public void Dispose() => registration.Dispose();
}
