using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class HotkeyBindingsTests
{
    private static readonly Hotkey CtrlShiftS = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'S');

    [Fact]
    public void GetUndSet_AdressierenJedeAktionEinzeln()
    {
        var settings = new AppSettings();
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            var hotkey = new Hotkey(HotkeyModifiers.Alt, 0x70 + (uint)action);
            HotkeyBindings.Set(settings, action, hotkey);
            Assert.Equal(hotkey, HotkeyBindings.Get(settings, action));
        }
    }

    [Fact]
    public void FindConflict_NenntDieAndereAktion()
    {
        var settings = new AppSettings();
        HotkeyBindings.Set(settings, HotkeyAction.CaptureEdit, CtrlShiftS);

        Assert.Equal(HotkeyAction.CaptureEdit, HotkeyBindings.FindConflict(settings, HotkeyAction.ColorPicker, CtrlShiftS));
    }

    [Fact]
    public void FindConflict_DieEigeneAktionIstKeinKonflikt()
    {
        var settings = new AppSettings();
        HotkeyBindings.Set(settings, HotkeyAction.CaptureEdit, CtrlShiftS);

        Assert.Null(HotkeyBindings.FindConflict(settings, HotkeyAction.CaptureEdit, CtrlShiftS));
    }

    [Fact]
    public void FindConflict_UnbelegtKollidiertNie()
    {
        var settings = new AppSettings(); // several actions are unassigned
        Assert.Null(HotkeyBindings.FindConflict(settings, HotkeyAction.OpenWorkspace, Hotkey.None));
    }

    [Fact]
    public void FindConflict_AndereModifikatorenSindEineAndereKombination()
    {
        var settings = new AppSettings(); // Print, Ctrl+Print, Alt+Print, Shift+Print
        Assert.Null(HotkeyBindings.FindConflict(settings, HotkeyAction.ColorPicker, new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x2C)));
        Assert.Equal(HotkeyAction.CaptureQuick, HotkeyBindings.FindConflict(settings, HotkeyAction.ColorPicker, new Hotkey(HotkeyModifiers.None, 0x2C)));
    }

    [Fact]
    public void FindActiveFallbackHolder_NenntDieAktionDieAufDemRueckfallLaeuft()
    {
        var effective = new Dictionary<HotkeyAction, Hotkey> { [HotkeyAction.CaptureQuick] = CtrlShiftS };
        var fallback = new Dictionary<HotkeyAction, bool> { [HotkeyAction.CaptureQuick] = true };

        Assert.Equal(HotkeyAction.CaptureQuick, HotkeyBindings.FindActiveFallbackHolder(effective, fallback, HotkeyAction.ColorPicker, CtrlShiftS));
    }

    [Fact]
    public void FindActiveFallbackHolder_HaltendeAktionSelbstUndNormaleBelegungenZaehlenNicht()
    {
        var other = new Hotkey(HotkeyModifiers.Ctrl, 'K');
        var effective = new Dictionary<HotkeyAction, Hotkey> { [HotkeyAction.CaptureQuick] = CtrlShiftS, [HotkeyAction.CaptureEdit] = other };
        var fallback = new Dictionary<HotkeyAction, bool> { [HotkeyAction.CaptureQuick] = true, [HotkeyAction.CaptureEdit] = false };

        Assert.Null(HotkeyBindings.FindActiveFallbackHolder(effective, fallback, HotkeyAction.CaptureQuick, CtrlShiftS));
        Assert.Null(HotkeyBindings.FindActiveFallbackHolder(effective, fallback, HotkeyAction.ColorPicker, other));
        Assert.Null(HotkeyBindings.FindActiveFallbackHolder(effective, fallback, HotkeyAction.ColorPicker, Hotkey.None));
    }

    [Fact]
    public void Label_HatFuerJedeAktionEinenDeutschenText()
    {
        foreach (var action in Enum.GetValues<HotkeyAction>())
            Assert.DoesNotContain(action.ToString(), HotkeyBindings.Label(action));
        Assert.Equal("Bereich aufnehmen mit Editor", HotkeyBindings.Label(HotkeyAction.CaptureEdit));
    }

    [Fact]
    public void StatusText_FunktioniertOderUnbelegt_SagtNichts()
    {
        var print = new Hotkey(HotkeyModifiers.None, 0x2C);
        Assert.Null(HotkeyBindings.StatusText(print, print, false));
        Assert.Null(HotkeyBindings.StatusText(Hotkey.None, Hotkey.None, false));
    }

    [Fact]
    public void StatusText_RueckfallWirdBenannt()
    {
        var print = new Hotkey(HotkeyModifiers.None, 0x2C);
        Assert.Equal(
            "von einem anderen Programm belegt; aktiv ist stattdessen: Strg + Umschalt + S",
            HotkeyBindings.StatusText(print, CtrlShiftS, usedFallback: true));
    }

    [Fact]
    public void StatusText_OhneRueckfall_NurDieBelegung()
    {
        var f5 = new Hotkey(HotkeyModifiers.None, 0x74);
        Assert.Equal("von einem anderen Programm belegt", HotkeyBindings.StatusText(f5, Hotkey.None, false));
    }
}
