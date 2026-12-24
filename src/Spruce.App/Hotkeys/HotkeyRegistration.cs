using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Spruce.Core.Settings;

namespace Spruce.App.Hotkeys;

/// <summary>Raw RegisterHotKey plumbing on a hidden message-only window. Knows nothing about fallbacks.</summary>
internal sealed class HotkeyRegistration : IHotkeyRegistrar
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly HwndSource window;
    private readonly Dictionary<HotkeyAction, int> ids = [];
    private readonly Dictionary<int, HotkeyAction> actions = [];
    private int nextId = 1;

    public HotkeyRegistration()
    {
        window = new HwndSource(new HwndSourceParameters("SpruceHotkeys") { ParentWindow = HwndMessage });
        window.AddHook(WndProc);
    }

    public event Action<HotkeyAction>? Pressed;

    /// <summary>Registers (replacing any earlier registration of the action); on failure returns false with the Win32 error.</summary>
    public bool TryRegister(HotkeyAction action, Hotkey hotkey, out int error)
    {
        error = 0;
        Unregister(action);
        if (hotkey.IsNone) return true;

        var id = nextId++;
        if (!RegisterHotKey(window.Handle, id, (uint)hotkey.Modifiers | MOD_NOREPEAT, hotkey.VirtualKey))
        {
            error = Marshal.GetLastWin32Error();
            return false;
        }
        ids[action] = id;
        actions[id] = action;
        return true;
    }

    public void Unregister(HotkeyAction action)
    {
        if (!ids.Remove(action, out var id)) return;
        actions.Remove(id);
        UnregisterHotKey(window.Handle, id);
    }

    public void UnregisterAll()
    {
        foreach (var action in new List<HotkeyAction>(ids.Keys)) Unregister(action);
    }

    public void Dispose()
    {
        UnregisterAll();
        window.RemoveHook(WndProc);
        window.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && actions.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            Pressed?.Invoke(action);
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
