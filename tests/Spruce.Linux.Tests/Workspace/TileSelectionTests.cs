using Spruce.Core.Storage;
using Spruce.Linux.Workspace;

namespace Spruce.Linux.Tests.Workspace;

/// <summary>Selection as in the Windows list (extended mode); what is selected is what gets deleted.</summary>
public sealed class TileSelectionTests
{
    private readonly List<CaptureViewModel> items;
    private readonly TileSelection selection;

    public TileSelectionTests()
    {
        var store = new WorkspaceStore(new PathLayout(Path.GetTempPath()), "x");
        items = "abcde".Select(c => new CaptureViewModel(new CaptureItem(c.ToString(), c + ".png", DateTimeOffset.Now, false), "Heute", store, () => { }))
            .ToList();
        selection = new TileSelection(() => items);
    }

    private string Selected => string.Concat(items.Where(i => i.IsSelected).Select(i => i.Id));

    private void Click(int index, bool ctrl = false, bool shift = false)
    {
        selection.Press(items[index], ctrl, shift);
        selection.Release();
    }

    [Fact]
    public void Klick_Strg_Umschalt()
    {
        Click(1);
        Assert.Equal("b", Selected);
        Click(3, shift: true);
        Assert.Equal("bcd", Selected);
        Click(0, shift: true); // from the same anchor, the other way
        Assert.Equal("ab", Selected);
        Click(4, ctrl: true);
        Assert.Equal("abe", Selected);
        Click(4, ctrl: true);
        Assert.Equal("ab", Selected);
        Click(3, ctrl: true);
        Click(4, ctrl: true, shift: true);
        Assert.Equal("abde", Selected);
        Click(2);
        Assert.Equal("c", Selected);
    }

    [Fact]
    public void DruckAufMarkierte_BehaeltDieAuswahl_BisZumLoslassen_UndBeimZiehen()
    {
        Click(0);
        Click(2, shift: true);

        selection.Press(items[1], ctrl: false, shift: false);
        Assert.Equal("abc", Selected); // may be dragged together
        selection.DragStarted();
        selection.Release();
        Assert.Equal("abc", Selected);

        Click(1);
        Assert.Equal("b", Selected);
    }

    [Fact]
    public void GeloeschteKachel_DieTastaturBleibtAnIhrerStelle()
    {
        Click(2);
        items.RemoveAt(2);
        Assert.Equal(-1, selection.CursorIndex);
        Assert.Equal(2, selection.Place);
    }

    [Fact]
    public void Rechtsklick_WaehltNurUnmarkierte()
    {
        Click(0);
        Click(1, ctrl: true);
        selection.RightPress(items[1]);
        Assert.Equal("ab", Selected);
        selection.RightPress(items[3]);
        Assert.Equal("d", Selected);
    }

    [Fact]
    public void Tasten_BewegenUndErweitern_UndStrgA()
    {
        Assert.Same(items[0], selection.MoveTo(0, shift: false));
        selection.MoveTo(1, shift: true);
        selection.MoveTo(2, shift: true);
        Assert.Equal("abc", Selected);
        Assert.Equal(2, selection.CursorIndex);
        selection.MoveTo(99, shift: false);
        Assert.Equal("e", Selected);
        selection.SelectAll();
        Assert.Equal("abcde", Selected);
    }

    [Fact]
    public void FehlenderAnker_NachDemFiltern_WaehltNurDasNeue()
    {
        Click(4);
        items.RemoveAt(4);
        Click(1, shift: true);
        Assert.Equal("b", Selected);
    }

    private void Groups(params int[] sizes)
    {
        var next = 0;
        foreach (var size in sizes)
            for (var i = 0; i < size; i++)
            {
                items[next].IsFirstInGroup = i == 0;
                items[next++].GroupCount = size;
            }
    }

    [Fact]
    public void Zeilen_NeueZeileJeGruppe_KopfNurInDerErsten()
    {
        Groups(3, 2);

        var rows = TileRows.Build(items, columns: 2);

        Assert.Equal(["ab", "c", "de"], rows.Select(r => string.Concat(r.Tiles.Select(t => t.Id))));
        Assert.Equal([true, false, true], rows.Select(r => r.HasHeader));
        Assert.Equal([3, 0, 2], rows.Select(r => r.Count));
        Assert.True(rows[0].SameAs(TileRows.Build(items, 2)[0]));
        Assert.False(rows[0].SameAs(TileRows.Build(items, 3)[0]));
    }

    [Theory]
    [InlineData(0, 0, 1, 2)]  // down, the line below is shorter: its last tile
    [InlineData(1, 0, 1, 2)]
    [InlineData(2, 0, -1, 0)] // up
    [InlineData(2, 0, 1, 3)]
    [InlineData(4, 0, -1, 2)]
    [InlineData(0, 0, -1, 0)] // nothing above
    [InlineData(1, 1, 0, 2)]  // right wraps
    [InlineData(2, -1, 0, 1)]
    public void Nachbar(int from, int dx, int dy, int expected)
    {
        Groups(3, 2);
        Assert.Equal(expected, TileRows.Neighbour(TileRows.Build(items, 2), from, dx, dy));
    }
}
