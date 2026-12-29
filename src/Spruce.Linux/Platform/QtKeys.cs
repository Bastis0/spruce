using Avalonia.Input;

namespace Spruce.Linux.Platform;

/// <summary>A key combination as KDE stores it: Qt's key code with the modifier bits. 0 is "no key".</summary>
public static class QtKeys
{
    private const int Shift = 0x02000000, Ctrl = 0x04000000, Alt = 0x08000000, Meta = 0x10000000;
    private const int F1 = 0x01000030;

    // usable on their own: keys nobody types with
    private static readonly (Key Key, int Code, string Name)[] Alone =
    [
        (Key.Snapshot, 0x01000009, "Druck"),
        (Key.Pause, 0x01000008, "Pause"),
    ];

    // only together with Ctrl, Alt or the Windows key
    private static readonly (Key Key, int Code, string Name)[] Combined =
    [
        (Key.Space, 0x20, "Leertaste"),
        (Key.Insert, 0x01000006, "Einfg"),
        (Key.Delete, 0x01000007, "Entf"),
        (Key.Home, 0x01000010, "Pos1"),
        (Key.End, 0x01000011, "Ende"),
        (Key.PageUp, 0x01000016, "Bild auf"),
        (Key.PageDown, 0x01000017, "Bild ab"),
    ];

    /// <summary>Null when the key may not be a global shortcut.</summary>
    public static int? From(Key key, KeyModifiers modifiers)
    {
        var bits = (modifiers.HasFlag(KeyModifiers.Shift) ? Shift : 0) | (modifiers.HasFlag(KeyModifiers.Control) ? Ctrl : 0)
            | (modifiers.HasFlag(KeyModifiers.Alt) ? Alt : 0) | (modifiers.HasFlag(KeyModifiers.Meta) ? Meta : 0);
        if (key is >= Key.F1 and <= Key.F24) return bits | (F1 + (key - Key.F1));
        if (Alone.FirstOrDefault(k => k.Key == key) is { Code: not 0 } alone) return bits | alone.Code;
        if ((bits & (Ctrl | Alt | Meta)) == 0) return null;
        if (key is >= Key.A and <= Key.Z) return bits | ('A' + (key - Key.A));
        // with Shift the desktop sees the sign above the digit, which depends on the layout: such a key would never fire
        if (key is >= Key.D0 and <= Key.D9) return (bits & Shift) != 0 ? null : bits | ('0' + (key - Key.D0));
        return Combined.FirstOrDefault(k => k.Key == key) is { Code: not 0 } other ? bits | other.Code : null;
    }

    /// <summary>German, as on Windows: "Strg + Umschalt + S".</summary>
    public static string Display(int code)
    {
        var key = code & 0x01ffffff;
        var name = Alone.Concat(Combined).FirstOrDefault(k => k.Code == key).Name
            ?? (key >= F1 && key < F1 + 24 ? "F" + (key - F1 + 1) : key is > 0x20 and < 0x7f ? ((char)key).ToString() : $"Taste 0x{key:X}");
        var parts = new[] { (Ctrl, "Strg"), (Alt, "Alt"), (Shift, "Umschalt"), (Meta, "Win") }
            .Where(m => (code & m.Item1) != 0).Select(m => m.Item2).Append(name);
        return string.Join(" + ", parts);
    }
}
