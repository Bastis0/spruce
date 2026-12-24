using System;
using Spruce.Core.Settings;

namespace Spruce.App.Hotkeys;

/// <summary>The raw registration plumbing behind <see cref="HotkeyService"/> (a fake in tests, no Win32 needed).</summary>
public interface IHotkeyRegistrar : IDisposable
{
    event Action<HotkeyAction>? Pressed;

    /// <summary>Registers (replacing any earlier registration of the action); false with the Win32 error when Windows refuses.</summary>
    bool TryRegister(HotkeyAction action, Hotkey hotkey, out int error);

    void UnregisterAll();
}
