using Spruce.Linux.Editor;

namespace Spruce.Linux.Tests;

public sealed class OpenEditorsTests
{
    private sealed class Fake : IEditorHandle
    {
        public bool IsDirty { get; set; }
        public bool SaveWorks { get; set; } = true;
        public List<string> Calls { get; } = [];
        private Action? closed;
        public void WhenClosed(Action action) => closed = action;

        public void FlushInput() => Calls.Add("flush");
        public void Bring() => Calls.Add("bring");
        public void AskToSave() => Calls.Add("ask");
        public void Close() => closed?.Invoke();

        public void SaveNow()
        {
            Calls.Add("save");
            if (SaveWorks) IsDirty = false;
        }
    }

    private readonly OpenEditors editors = new();

    [Fact]
    public void DieselbeAufnahme_WirdNichtZweimalGeoeffnet()
    {
        var made = 0;
        var fake = new Fake();

        Assert.True(editors.Open("Standard", "a", () => { made++; return fake; }));
        Assert.False(editors.Open("Standard", "a", () => { made++; return new Fake(); }));

        Assert.Equal(1, made);
        Assert.Contains("bring", fake.Calls);
    }

    /// <summary>Unlike under Windows, "a" and "A" are two files here and each gets its own editor.</summary>
    [Fact]
    public void GrossUndKleinschreibung_SindZweiAufnahmen()
    {
        Assert.True(editors.Open("Standard", "a", () => new Fake()));
        Assert.True(editors.Open("Standard", "A", () => new Fake()));

        Assert.True(editors.IsOpen("Standard", "A"));
        Assert.False(editors.IsOpen("standard", "a"));
    }

    [Fact]
    public void NachDemSchliessen_WirdNeuGeoeffnet()
    {
        var first = new Fake();
        editors.Open("Standard", "a", () => first);
        first.Close();

        Assert.True(editors.Open("Standard", "a", () => new Fake()));
    }

    [Fact]
    public void Beenden_FragtImErstenUngespeicherten_UndSchliesstNichts()
    {
        var clean = new Fake();
        var dirty = new Fake { IsDirty = true };
        editors.Open("Standard", "a", () => clean);
        editors.Open("Standard", "b", () => dirty);

        Assert.False(editors.MayExit());

        Assert.Contains("flush", clean.Calls); // typed text counts before we ask
        Assert.Equal(["flush", "bring", "ask"], dirty.Calls);
        Assert.DoesNotContain("ask", clean.Calls);
        Assert.Equal(2, editors.Count);
    }

    [Fact]
    public void Beenden_OhneAenderungen_IstErlaubt()
    {
        editors.Open("Standard", "a", () => new Fake());

        Assert.True(editors.MayExit());
    }

    [Fact]
    public void Signal_SpeichertAlleUngespeicherten()
    {
        var dirty = new Fake { IsDirty = true };
        var clean = new Fake();
        editors.Open("Standard", "a", () => dirty);
        editors.Open("Standard", "b", () => clean);

        editors.SaveAll();

        Assert.Equal(["flush", "save"], dirty.Calls);
        Assert.Equal(["flush"], clean.Calls);
    }
}
