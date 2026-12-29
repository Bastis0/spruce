using Avalonia.Input;
using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class KdeShortcutTests
{
    [Theory]
    [InlineData(Key.Snapshot, KeyModifiers.None, 0x01000009, "Druck")]
    [InlineData(Key.Snapshot, KeyModifiers.Control, 0x05000009, "Strg + Druck")]
    [InlineData(Key.F9, KeyModifiers.None, 0x01000038, "F9")]
    [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, 0x06000053, "Strg + Umschalt + S")]
    [InlineData(Key.D5, KeyModifiers.Alt, 0x08000035, "Alt + 5")]
    [InlineData(Key.PageDown, KeyModifiers.Meta, 0x11000017, "Win + Bild ab")]
    public void Taste_AlsZahlVonQt_UndAlsText(Key key, KeyModifiers modifiers, int qt, string text)
    {
        Assert.Equal(qt, QtKeys.From(key, modifiers));
        Assert.Equal(text, QtKeys.Display(qt));
    }

    [Theory]
    [InlineData(Key.S, KeyModifiers.None)] // would take the letter away from every program
    [InlineData(Key.S, KeyModifiers.Shift)]
    [InlineData(Key.LeftCtrl, KeyModifiers.Control)]
    [InlineData(Key.Enter, KeyModifiers.Control)]
    [InlineData(Key.D5, KeyModifiers.Control | KeyModifiers.Shift)] // Shift+5 is "%" to the desktop: it would never fire
    public void NichtJedeTasteGeht(Key key, KeyModifiers modifiers) => Assert.Null(QtKeys.From(key, modifiers));

    [Fact]
    public async Task WaehrendDesSetzensUndKurzDanach_LoestKeinKurzbefehlEtwasAus()
    {
        long now = 1000;
        var gate = new KeyGate(() => now);
        var written = new TaskCompletionSource<string?>();
        Assert.False(gate.Closed);

        var assigning = gate.HoldAsync(() => written.Task);
        Assert.True(gate.Closed); // the new key may still be held down and repeat
        written.SetResult("x");
        Assert.Equal("x", await assigning);

        now += 900;
        Assert.True(gate.Closed);
        now += 200;
        Assert.False(gate.Closed);
    }

    private sealed class Store : IShortcutStore
    {
        public Dictionary<string, int> Keys = new() { ["capture"] = 0x01000009, ["edit"] = 0x05000009 };
        public Dictionary<int, ShortcutOwner> Foreign = [];
        public bool Ignores;

        public Task<IReadOnlyDictionary<string, int>> KeysAsync() => Task.FromResult<IReadOnlyDictionary<string, int>>(new Dictionary<string, int>(Keys));

        public Task<ShortcutOwner?> OwnerAsync(int key) => Task.FromResult(
            Keys.FirstOrDefault(p => p.Value == key) is { Key: { } own } ? new ShortcutOwner(true, own, "Spruce", "Spruce: " + own)
            : Foreign.GetValueOrDefault(key));

        public Task SetAsync(string id, int key)
        {
            if (!Ignores) Keys[id] = key;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task FreieTaste_WirdGesetzt_UndLeereEntfernt()
    {
        var store = new Store();

        Assert.Null(await ShortcutAssignment.AssignAsync(store, "capture", 0x01000038));
        Assert.Equal(0x01000038, store.Keys["capture"]);
        Assert.Null(await ShortcutAssignment.AssignAsync(store, "capture", 0));
        Assert.Equal(0, store.Keys["capture"]);
        Assert.Null(await ShortcutAssignment.AssignAsync(store, "edit", 0x05000009)); // its own key again
    }

    [Fact]
    public async Task BelegteTaste_WirdNieGenommen_UndDerInhaberGenannt()
    {
        var store = new Store();
        store.Foreign[0x01000038] = new ShortcutOwner(false, "_launch", "Spectacle", "Bildschirmfoto");

        var other = await ShortcutAssignment.AssignAsync(store, "capture", 0x01000038);
        var own = await ShortcutAssignment.AssignAsync(store, "capture", 0x05000009);

        Assert.Equal("F9 gehört schon „Spectacle“ (Bildschirmfoto).", other);
        Assert.Equal("Strg + Druck gehört schon zu „Spruce: edit“.", own);
        Assert.Equal(0x01000009, store.Keys["capture"]);
    }

    [Fact]
    public async Task NimmtDasSystemDieTasteNicht_WirdDasGesagt()
    {
        var store = new Store { Ignores = true };

        Assert.Equal("Das System hat F9 nicht übernommen.", await ShortcutAssignment.AssignAsync(store, "capture", 0x01000038));
    }
}
