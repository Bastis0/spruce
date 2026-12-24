using System;
using Microsoft.Win32;

namespace Spruce.App.Settings;

/// <summary>The one registry value behind the Print key (HKCU\Control Panel\Keyboard\PrintScreenKeyForSnippingTool).</summary>
public interface IPrintScreenKey
{
    /// <summary>The DWORD, or null when the value does not exist.</summary>
    int? Read();

    void Write(int value);
}

/// <summary>The real registry value. This and the autostart Run key are the only places Spruce writes to the registry.</summary>
public sealed class RegistryPrintScreenKey : IPrintScreenKey
{
    private const string KeyPath = @"Control Panel\Keyboard";
    private const string ValueName = "PrintScreenKeyForSnippingTool";

    public int? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
        return key?.GetValue(ValueName) is int value ? value : null;
    }

    public void Write(int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
        key.SetValue(ValueName, value, RegistryValueKind.DWord);
    }
}

/// <summary>
/// Windows 11 gives the Print key to the Snipping Tool, which makes registering it as a hotkey fail. 1 = Windows keeps the key,
/// 0 = it is free for other programs. The overloads taking an <see cref="IPrintScreenKey"/> are for tests and the render check.
/// </summary>
public static class PrintScreenPolicy
{
    private const int Windows11Build = 22000;

    public static bool IsPrintScreenTakenByWindows() => IsPrintScreenTakenByWindows(new RegistryPrintScreenKey());

    public static void ClaimPrintScreen(bool claim) => ClaimPrintScreen(new RegistryPrintScreenKey(), claim);

    /// <summary>A missing value means the Windows default, which on Windows 11 is "taken".</summary>
    public static bool IsPrintScreenTakenByWindows(IPrintScreenKey key, bool? isWindows11 = null)
    {
        var value = key.Read();
        if (value is { } v) return v != 0;
        return isWindows11 ?? Environment.OSVersion.Version.Build >= Windows11Build;
    }

    /// <summary>Claiming writes 0 (Windows lets go of the key); giving it back writes 1.</summary>
    public static void ClaimPrintScreen(IPrintScreenKey key, bool claim) => key.Write(claim ? 0 : 1);
}
