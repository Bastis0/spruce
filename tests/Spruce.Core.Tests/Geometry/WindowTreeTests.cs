using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Geometry;

public class WindowTreeTests
{
    // A window (0,0 400x300) with a side panel (0,0 100x300) holding a button (10,10 80x20),
    // and a content pane (100,0 300x300); below it another window (300,200 400x300).
    private static readonly PixelRect Main = new(0, 0, 400, 300);
    private static readonly PixelRect Panel = new(0, 0, 100, 300);
    private static readonly PixelRect Button = new(10, 10, 80, 20);
    private static readonly PixelRect Content = new(100, 0, 300, 300);
    private static readonly PixelRect Behind = new(300, 200, 400, 300);
    private static readonly PixelRect Monitor = new(0, 0, 1000, 800);

    private static WindowTree Tree() => new(
    [
        new WindowNode(Main, -1),
        new WindowNode(Panel, 0),
        new WindowNode(Button, 1),
        new WindowNode(Content, 0),
        new WindowNode(Behind, -1),
    ]);

    [Fact]
    public void Kette_VomTiefstenKindBisZumFenster()
    {
        Assert.Equal([Button, Panel, Main], Tree().ChainAt(new PixelPoint(20, 15)));
        Assert.Equal([Content, Main], Tree().ChainAt(new PixelPoint(350, 250))); // the main window covers the one behind
        Assert.Equal([Behind], Tree().ChainAt(new PixelPoint(500, 400)));
        Assert.Empty(Tree().ChainAt(new PixelPoint(900, 700)));
    }

    [Fact]
    public void GleicheRechteckeInDerKette_ErscheinenNurEinmal()
    {
        var tree = new WindowTree([new WindowNode(Main, -1), new WindowNode(Main, 0), new WindowNode(Button, 1)]);
        Assert.Equal([Button, Main], tree.ChainAt(new PixelPoint(20, 15)));
    }

    [Fact]
    public void KindOhneGueltigenElternteil_WirdIgnoriert()
    {
        var tree = new WindowTree([new WindowNode(Main, -1), new WindowNode(Button, 7), new WindowNode(Panel, 3)]);
        Assert.Equal([Main], tree.ChainAt(new PixelPoint(20, 15)));
    }

    [Fact]
    public void Auswahl_BeginntAmTiefsten_MausradHochWeitetBisZumMonitor_RunterVerengt()
    {
        var picker = new WindowPicker(Tree(), [Monitor]);
        picker.MoveTo(new PixelPoint(20, 15));
        Assert.Equal(Button, picker.Current);

        picker.Widen(); Assert.Equal(Panel, picker.Current);
        picker.Widen(); Assert.Equal(Main, picker.Current);
        picker.Widen(); Assert.Equal(Monitor, picker.Current);
        picker.Widen(); Assert.Equal(Monitor, picker.Current); // the widest there is

        picker.Narrow(); Assert.Equal(Main, picker.Current);
        picker.Narrow(); picker.Narrow(); picker.Narrow();
        Assert.Equal(Button, picker.Current); // the deepest is the narrowest
    }

    [Fact]
    public void GeweiteteAuswahl_BleibtBeimBewegenInnerhalbErhalten_UndFaelltAusserhalbZurueck()
    {
        var picker = new WindowPicker(Tree(), [Monitor]);
        picker.MoveTo(new PixelPoint(20, 15));
        picker.Widen(); picker.Widen(); // the whole window
        picker.MoveTo(new PixelPoint(350, 100)); // into the content pane: still inside the whole window
        Assert.Equal(Main, picker.Current);

        picker.MoveTo(new PixelPoint(500, 400)); // left it: the deepest under the pointer again
        Assert.Equal(Behind, picker.Current);
    }

    [Fact]
    public void OhneFenster_DerMonitor_SonstNichts()
    {
        var picker = new WindowPicker(Tree(), [Monitor]);
        picker.MoveTo(new PixelPoint(900, 700));
        Assert.Equal(Monitor, picker.Current);
        picker.MoveTo(new PixelPoint(5000, 5000));
        Assert.Null(picker.Current);
    }
}
