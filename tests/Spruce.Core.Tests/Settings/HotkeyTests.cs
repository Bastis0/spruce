using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class HotkeyTests
{
    [Theory]
    [InlineData("PrintScreen", HotkeyModifiers.None, 0x2Cu)]
    [InlineData("Ctrl+PrintScreen", HotkeyModifiers.Ctrl, 0x2Cu)]
    [InlineData("Ctrl+Alt+Shift+Win+F24", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win, 0x87u)]
    [InlineData("Alt+A", HotkeyModifiers.Alt, 0x41u)]
    [InlineData("Shift+0", HotkeyModifiers.Shift, 0x30u)]
    [InlineData("Win+PageDown", HotkeyModifiers.Win, 0x22u)]
    public void Parse_ErkenntModifikatorenUndTaste(string text, HotkeyModifiers mods, uint vk)
    {
        var h = Hotkey.Parse(text);
        Assert.Equal(new Hotkey(mods, vk), h);
    }

    [Fact]
    public void Parse_IstCaseInsensitiv_UndToleriertLeerzeichen()
    {
        Assert.Equal(Hotkey.Parse("Ctrl+PrintScreen"), Hotkey.Parse(" ctrl + printscreen "));
        Assert.Equal(Hotkey.Parse("Ctrl+Alt+F5"), Hotkey.Parse("ALT+CTRL+f5"));
    }

    [Fact]
    public void None_IstUnbelegtMitTaste0()
    {
        var h = Hotkey.Parse("none")!.Value;
        Assert.True(h.IsNone);
        Assert.Equal(0u, h.VirtualKey);
        Assert.Equal("None", h.ToStorageString());
        Assert.Equal(Hotkey.None, h);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+None")]
    [InlineData("Ctrl+Foo")]
    [InlineData("F25")]
    [InlineData("Ctrl++A")]
    public void Parse_Unlesbar_LiefertNull(string text)
    {
        Assert.Null(Hotkey.Parse(text));
    }

    [Fact]
    public void Parse_Null_LiefertNull()
    {
        Assert.Null(Hotkey.Parse(null!));
    }

    [Theory]
    [InlineData("PrintScreen")]
    [InlineData("Ctrl+PrintScreen")]
    [InlineData("Ctrl+Alt+Shift+Win+Escape")]
    [InlineData("Ctrl+Space")]
    [InlineData("Shift+F1")]
    [InlineData("Alt+Enter")]
    [InlineData("Tab")]
    [InlineData("Insert")]
    [InlineData("Delete")]
    [InlineData("Home")]
    [InlineData("End")]
    [InlineData("PageUp")]
    [InlineData("0x5B")]
    [InlineData("Ctrl+0xBA")]
    [InlineData("Z")]
    [InlineData("9")]
    [InlineData("None")]
    public void ToStorageString_RoundTrip_UndFesteReihenfolge(string text)
    {
        Assert.Equal(text, Hotkey.Parse(text)!.Value.ToStorageString());
    }

    [Fact]
    public void ToStorageString_NormalisiertReihenfolgeDerModifikatoren()
    {
        Assert.Equal("Ctrl+Alt+Shift+Win+A", Hotkey.Parse("Win+Shift+Alt+Ctrl+A")!.Value.ToStorageString());
    }

    [Fact]
    public void TasteNull_IstImmerGleichNone_UnabhaengigVonModifikatoren()
    {
        var h = new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0);
        Assert.Equal(Hotkey.None, h);
        Assert.Equal(HotkeyModifiers.None, h.Modifiers);
        Assert.True(h.IsNone);
        Assert.Equal("None", h.ToStorageString());
        Assert.Equal(h, h with { Modifiers = HotkeyModifiers.Win });
    }

    [Fact]
    public void Modifier_HabenDieWin32Werte()
    {
        Assert.Equal(1, (int)HotkeyModifiers.Alt);
        Assert.Equal(2, (int)HotkeyModifiers.Ctrl);
        Assert.Equal(4, (int)HotkeyModifiers.Shift);
        Assert.Equal(8, (int)HotkeyModifiers.Win);
    }
}
