using Spruce.Core.Settings;

namespace Spruce.Core.Tests.Settings;

public class HotkeyPlanTests
{
    private static readonly Hotkey Print = new(HotkeyModifiers.None, 0x2C);
    private static readonly Hotkey CtrlPrint = new(HotkeyModifiers.Ctrl, 0x2C);
    private static readonly Hotkey CtrlShiftS = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'S');
    private static readonly Hotkey CtrlShiftD = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 'D');

    private static Dictionary<HotkeyAction, Hotkey> Requested() => new()
    {
        [HotkeyAction.CaptureQuick] = Print,
        [HotkeyAction.CaptureEdit] = CtrlPrint,
        [HotkeyAction.CaptureActiveWindow] = new(HotkeyModifiers.Alt, 0x2C),
    };

    [Fact]
    public void AlleHotkeysFreiBleibenWieAngefordert()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (_, _) => true);

        Assert.Equal(Print, plan.Effective[HotkeyAction.CaptureQuick]);
        Assert.Equal(CtrlPrint, plan.Effective[HotkeyAction.CaptureEdit]);
        Assert.All(plan.UsedFallback.Values, used => Assert.False(used));
    }

    [Fact]
    public void BelegteDruckTasteWeichtStillAufStrgUmschaltSAus()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (_, h) => h != Print);

        Assert.Equal(CtrlShiftS, plan.Effective[HotkeyAction.CaptureQuick]);
        Assert.True(plan.UsedFallback[HotkeyAction.CaptureQuick]);
        Assert.Equal(CtrlPrint, plan.Effective[HotkeyAction.CaptureEdit]);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureEdit]);
    }

    [Fact]
    public void BelegteStrgDruckWeichtAufStrgUmschaltDAus()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (_, h) => h != CtrlPrint);

        Assert.Equal(CtrlShiftD, plan.Effective[HotkeyAction.CaptureEdit]);
        Assert.True(plan.UsedFallback[HotkeyAction.CaptureEdit]);
    }

    [Fact]
    public void ScheitertAuchDerRueckfall_IstDieWirksameBelegungNone()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (a, _) => a != HotkeyAction.CaptureQuick);

        Assert.True(plan.Effective[HotkeyAction.CaptureQuick].IsNone);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureQuick]);
    }

    [Fact]
    public void AndereAktionenHabenKeinenRueckfall()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (a, _) => a != HotkeyAction.CaptureActiveWindow);

        Assert.True(plan.Effective[HotkeyAction.CaptureActiveWindow].IsNone);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureActiveWindow]);
    }

    [Fact]
    public void NoneWirdNichtRegistriert()
    {
        var requested = new Dictionary<HotkeyAction, Hotkey> { [HotkeyAction.CaptureQuick] = Hotkey.None };
        var calls = 0;

        var plan = HotkeyPlan.Resolve(requested, (_, _) => { calls++; return true; });

        Assert.Equal(0, calls);
        Assert.True(plan.Effective[HotkeyAction.CaptureQuick].IsNone);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureQuick]);
    }

    [Fact]
    public void ErgebnisEnthaeltJedeAktion()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (_, _) => true);

        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            Assert.True(plan.Effective.ContainsKey(action));
            Assert.True(plan.UsedFallback.ContainsKey(action));
        }
    }

    [Fact]
    public void RueckfallGleichAngefordert_WirdNichtZweimalVersucht()
    {
        var requested = new Dictionary<HotkeyAction, Hotkey> { [HotkeyAction.CaptureQuick] = CtrlShiftS };
        var calls = 0;

        var plan = HotkeyPlan.Resolve(requested, (_, _) => { calls++; return false; });

        Assert.Equal(1, calls);
        Assert.True(plan.Effective[HotkeyAction.CaptureQuick].IsNone);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureQuick]);
    }

    [Fact]
    public void QuickUndEditScheitern_BeideWeichenAus()
    {
        var plan = HotkeyPlan.Resolve(Requested(), (_, h) => h != Print && h != CtrlPrint);

        Assert.Equal(CtrlShiftS, plan.Effective[HotkeyAction.CaptureQuick]);
        Assert.Equal(CtrlShiftD, plan.Effective[HotkeyAction.CaptureEdit]);
        Assert.True(plan.UsedFallback[HotkeyAction.CaptureQuick]);
        Assert.True(plan.UsedFallback[HotkeyAction.CaptureEdit]);
        Assert.False(plan.UsedFallback[HotkeyAction.CaptureActiveWindow]);
    }
}
