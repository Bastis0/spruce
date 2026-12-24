using System.Globalization;

namespace Spruce.Core.Settings;

/// <summary>Modifier keys of a global hotkey; the values equal the Win32 MOD_* constants.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A global hotkey: modifiers plus a Win32 virtual-key code. VirtualKey 0 means "unassigned".</summary>
public readonly record struct Hotkey
{
    /// <summary>Modifiers without a key mean nothing: such a value is normalized to <see cref="None"/>.</summary>
    public Hotkey(HotkeyModifiers modifiers, uint virtualKey)
    {
        VirtualKey = virtualKey;
        Modifiers = virtualKey == 0 ? HotkeyModifiers.None : modifiers;
    }

    public HotkeyModifiers Modifiers { get; init; }

    public uint VirtualKey { get; init; }

    public static Hotkey None => default;

    public bool Equals(Hotkey other) =>
        VirtualKey == other.VirtualKey && (IsNone || Modifiers == other.Modifiers);

    public override int GetHashCode() => IsNone ? 0 : HashCode.Combine(Modifiers, VirtualKey);

    public bool IsNone => VirtualKey == 0;

    private static readonly (HotkeyModifiers Flag, string Name)[] ModifierNames =
    [
        (HotkeyModifiers.Ctrl, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift"),
        (HotkeyModifiers.Win, "Win"),
    ];

    private static readonly Dictionary<string, uint> KeysByName = BuildKeyTable();
    private static readonly Dictionary<uint, string> NamesByKey = KeysByName.ToDictionary(p => p.Value, p => p.Key);

    private static Dictionary<string, uint> BuildKeyTable()
    {
        var table = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            ["PrintScreen"] = 0x2C,
            ["Space"] = 0x20,
            ["Enter"] = 0x0D,
            ["Tab"] = 0x09,
            ["Escape"] = 0x1B,
            ["Insert"] = 0x2D,
            ["Delete"] = 0x2E,
            ["Home"] = 0x24,
            ["End"] = 0x23,
            ["PageUp"] = 0x21,
            ["PageDown"] = 0x22,
        };
        for (uint i = 1; i <= 24; i++) table[$"F{i}"] = 0x6F + i;
        for (var c = 'A'; c <= 'Z'; c++) table[c.ToString()] = c;
        for (var c = '0'; c <= '9'; c++) table[c.ToString()] = c;
        return table;
    }

    /// <summary>Parses "Ctrl+Alt+PrintScreen" (case-insensitive) or "None"; null when the text cannot be understood.</summary>
    public static Hotkey? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var tokens = text.Split('+', StringSplitOptions.TrimEntries);
        if (tokens.Any(t => t.Length == 0)) return null;

        var key = tokens[^1];
        if (tokens.Length == 1 && key.Equals("None", StringComparison.OrdinalIgnoreCase)) return None;

        var modifiers = HotkeyModifiers.None;
        foreach (var token in tokens[..^1])
        {
            var match = ModifierNames.FirstOrDefault(m => m.Name.Equals(token, StringComparison.OrdinalIgnoreCase));
            if (match.Name is null) return null;
            modifiers |= match.Flag;
        }

        if (KeysByName.TryGetValue(key, out var vk)) return new Hotkey(modifiers, vk);
        // Fallback for keys without a name: "0x5B"
        if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(key.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out vk)
            && vk is > 0 and <= 0xFF)
            return new Hotkey(modifiers, vk);
        return null;
    }

    /// <summary>"Ctrl+Alt+Shift+Win+Key", or "None" when unassigned.</summary>
    public string ToStorageString()
    {
        if (IsNone) return "None";
        var mods = Modifiers;
        var parts = ModifierNames.Where(m => mods.HasFlag(m.Flag)).Select(m => m.Name).ToList();
        parts.Add(NamesByKey.TryGetValue(VirtualKey, out var name) ? name : $"0x{VirtualKey:X2}");
        return string.Join('+', parts);
    }

    /// <summary>True when the key has a storage name (letters, digits, F1..F24 and the named special keys), i.e. it survives a save.</summary>
    public static bool IsNamedKey(uint virtualKey) => NamesByKey.ContainsKey(virtualKey);

    private static readonly Dictionary<uint, string> GermanKeyNames = new()
    {
        [0x2C] = "Druck",
        [0x20] = "Leertaste",
        [0x0D] = "Eingabe",
        [0x2E] = "Entf",
        [0x2D] = "Einfg",
        [0x24] = "Pos1",
        [0x23] = "Ende",
        [0x21] = "Bild auf",
        [0x22] = "Bild ab",
        [0x09] = "Tab",
        [0x1B] = "Esc",
    };

    private static readonly (HotkeyModifiers Flag, string Name)[] GermanModifierNames =
    [
        (HotkeyModifiers.Ctrl, "Strg"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Umschalt"),
        (HotkeyModifiers.Win, "Win"),
    ];

    /// <summary>German text for the settings window, e.g. "Strg + Umschalt + S", "Alt + Druck"; "nicht belegt" when unassigned.</summary>
    public string ToDisplayString()
    {
        if (IsNone) return "nicht belegt";
        var mods = Modifiers;
        var parts = GermanModifierNames.Where(m => mods.HasFlag(m.Flag)).Select(m => m.Name).ToList();
        parts.Add(GermanKeyNames.TryGetValue(VirtualKey, out var german) ? german
            : NamesByKey.TryGetValue(VirtualKey, out var name) ? name
            : $"Taste 0x{VirtualKey:X2}");
        return string.Join(" + ", parts);
    }
}
