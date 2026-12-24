using System.Linq;
using System.Windows.Input;
using Spruce.App.Editor;
using Spruce.App.Settings;
using Spruce.Core.Settings;

namespace Spruce.App.Tests;

/// <summary>Editor shortcuts must never collide with Spruce's global hotkeys, which always win (B2).</summary>
public sealed class EditorShortcutTests
{
    private static Hotkey AsHotkey(ModifierKeys modifiers, Key key) =>
        new(HotkeyKeyMap.ToModifiers(modifiers), (uint)KeyInterop.VirtualKeyFromKey(key));

    [Fact]
    public void KeinEditorKuerzelIstEinRueckfallDerGlobalenHotkeys()
    {
        var fallbacks = new[] { HotkeyPlan.QuickFallback, HotkeyPlan.EditFallback };
        var clashes = EditorShortcuts.All.Where(s => fallbacks.Contains(AsHotkey(s.Modifiers, s.Key))).ToList();
        Assert.True(clashes.Count == 0, "Kollision: " + string.Join(", ", clashes.Select(c => $"{c.Modifiers}+{c.Key} ({c.Command})")));
    }

    [Fact]
    public void KeinEditorKuerzelIstEinGlobalerStandardHotkey()
    {
        var settings = new AppSettings();
        var defaults = System.Enum.GetValues<HotkeyAction>().Select(a => HotkeyBindings.Get(settings, a)).Where(h => !h.IsNone).ToList();
        Assert.DoesNotContain(EditorShortcuts.All, s => defaults.Contains(AsHotkey(s.Modifiers, s.Key)));
    }

    [Fact]
    public void SpeichernUnterIstF12_UndStrgUmschaltSIstKeinEditorKuerzel()
    {
        Assert.Equal(EditorCommand.SaveAs, EditorShortcuts.Find(ModifierKeys.None, Key.F12));
        Assert.Null(EditorShortcuts.Find(ModifierKeys.Control | ModifierKeys.Shift, Key.S));
        Assert.Equal(EditorCommand.Save, EditorShortcuts.Find(ModifierKeys.Control, Key.S));
        Assert.True(EditorShortcuts.WorksWhileTyping(EditorCommand.SaveAs));
    }

    [Fact]
    public void JedeKombinationIstEindeutig() =>
        Assert.Equal(EditorShortcuts.All.Count, EditorShortcuts.All.Select(s => (s.Modifiers, s.Key)).Distinct().Count());
}
