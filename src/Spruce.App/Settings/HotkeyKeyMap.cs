using System.Windows.Input;
using Spruce.Core.Settings;

namespace Spruce.App.Settings;

/// <summary>What a recorded key press means for a hotkey.</summary>
public enum RecordedKeyKind
{
    /// <summary>A usable key: <see cref="RecordedKey.Hotkey"/> is set.</summary>
    Hotkey,

    /// <summary>A lone modifier (Strg, Alt, Umschalt, Win): not a hotkey, keep waiting.</summary>
    Modifier,

    /// <summary>A key a hotkey cannot be saved with (no name in the settings file).</summary>
    Unsupported,
}

public readonly record struct RecordedKey(RecordedKeyKind Kind, Hotkey Hotkey);

/// <summary>Pure translation of a WPF key press (key plus held modifiers) into a Core <see cref="Spruce.Core.Settings.Hotkey"/>.</summary>
public static class HotkeyKeyMap
{
    public static RecordedKey Translate(Key key, ModifierKeys modifiers)
    {
        if (IsModifierKey(key)) return new RecordedKey(RecordedKeyKind.Modifier, Hotkey.None);

        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey == 0 || !Spruce.Core.Settings.Hotkey.IsNamedKey(virtualKey)) return new RecordedKey(RecordedKeyKind.Unsupported, Hotkey.None);

        return new RecordedKey(RecordedKeyKind.Hotkey, new Hotkey(ToModifiers(modifiers), virtualKey));
    }

    public static HotkeyModifiers ToModifiers(ModifierKeys modifiers)
    {
        var result = HotkeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= HotkeyModifiers.Ctrl;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= HotkeyModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= HotkeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= HotkeyModifiers.Win;
        return result;
    }

    public static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    /// <summary>The key a key event is really about: with Alt held WPF reports <see cref="Key.System"/> and puts the key into SystemKey.</summary>
    public static Key Resolve(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key,
    };
}
