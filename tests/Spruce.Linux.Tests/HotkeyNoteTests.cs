using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public class HotkeyNoteTests
{
    [Theory]
    [InlineData("Ctrl+Shift+S", "Globale Tasten eingerichtet: Ctrl+Shift+S", false)]
    [InlineData("", "Keine Taste vergeben – in den Systemeinstellungen unter „Kurzbefehle“ bei Spruce eintragen", true)]
    [InlineData(null, "Globale Tasten nicht eingerichtet – Details in spruce.log", true)]
    public void Hinweis_SagtWasWirklichGilt(string? trigger, string text, bool isError) =>
        Assert.Equal((text, isError), GlobalHotkeys.SetUpNote(trigger));
}
