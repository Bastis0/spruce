using Avalonia.Input;
using System.Linq;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Tests;

/// <summary>Editor shortcuts must never collide with Spruce's global hotkeys, which always win (B2).</summary>
public sealed class EditorShortcutTests
{
    [Fact]
    public void KeinEditorKuerzelBenutztDieDruckTaste_DieSpruceAlsGlobaleTasteVorschlaegt() =>
        Assert.DoesNotContain(EditorShortcuts.All, s => s.Key is Key.PrintScreen or Key.Snapshot);

    [Fact]
    public void SpeichernUnterIstF12_UndStrgUmschaltSIstKeinEditorKuerzel()
    {
        Assert.Equal(EditorCommand.SaveAs, EditorShortcuts.Find(KeyModifiers.None, Key.F12));
        Assert.Null(EditorShortcuts.Find(KeyModifiers.Control | KeyModifiers.Shift, Key.S));
        Assert.Equal(EditorCommand.Save, EditorShortcuts.Find(KeyModifiers.Control, Key.S));
        Assert.True(EditorShortcuts.WorksWhileTyping(EditorCommand.SaveAs));
    }

    [Fact]
    public void JedeKombinationIstEindeutig() =>
        Assert.Equal(EditorShortcuts.All.Count, EditorShortcuts.All.Select(s => (s.Modifiers, s.Key)).Distinct().Count());
}
