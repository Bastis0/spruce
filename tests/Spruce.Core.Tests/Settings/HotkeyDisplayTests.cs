using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class HotkeyDisplayTests
{
    [Theory]
    [InlineData("Ctrl+Shift+S", "Strg + Umschalt + S")]
    [InlineData("PrintScreen", "Druck")]
    [InlineData("Alt+PrintScreen", "Alt + Druck")]
    [InlineData("Ctrl+Alt+Shift+Win+F12", "Strg + Alt + Umschalt + Win + F12")]
    [InlineData("Ctrl+Space", "Strg + Leertaste")]
    [InlineData("Enter", "Eingabe")]
    [InlineData("Delete", "Entf")]
    [InlineData("Insert", "Einfg")]
    [InlineData("Home", "Pos1")]
    [InlineData("End", "Ende")]
    [InlineData("PageUp", "Bild auf")]
    [InlineData("Shift+PageDown", "Umschalt + Bild ab")]
    [InlineData("Tab", "Tab")]
    [InlineData("Escape", "Esc")]
    [InlineData("Win+7", "Win + 7")]
    public void ToDisplayString_LiefertDeutscheBezeichnungen(string storage, string expected)
    {
        Assert.Equal(expected, Hotkey.Parse(storage)!.Value.ToDisplayString());
    }

    [Fact]
    public void ToDisplayString_Unbelegt()
    {
        Assert.Equal("nicht belegt", Hotkey.None.ToDisplayString());
    }

    [Fact]
    public void ToDisplayString_TasteOhneNamen_ZeigtDenCode()
    {
        Assert.Equal("Strg + Taste 0x5B", new Hotkey(HotkeyModifiers.Ctrl, 0x5B).ToDisplayString());
    }

    [Theory]
    [InlineData(0x2Cu, true)]
    [InlineData(0x41u, true)]
    [InlineData(0x7Bu, true)]
    [InlineData(0x60u, false)] // numpad 0 has no storage name
    [InlineData(0x5Bu, false)]
    public void IsNamedKey_KenntDieBenanntenTasten(uint vk, bool named)
    {
        Assert.Equal(named, Hotkey.IsNamedKey(vk));
    }
}
