using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

public class TextRenderingTests
{
    static readonly SKColor Accent = new(0x1F, 0x5C, 0x3A);
    static readonly SKColor Yellow = new(0xFF, 0xFF, 0x00);

    static SKBitmap Render(SKBitmap src, AnnotationDocument doc) => new SkiaAnnotationRenderer().Render(src, doc);

    /// <summary>Counts pixels in the region that differ from the given background color.</summary>
    static int CountNot(SKBitmap bmp, SKRectI region, SKColor background)
    {
        var n = 0;
        for (var y = region.Top; y < region.Bottom; y++)
            for (var x = region.Left; x < region.Right; x++)
                if (bmp.GetPixel(x, y) != background) n++;
        return n;
    }

    static bool SameRegion(SKBitmap a, SKBitmap b, SKRectI region)
    {
        for (var y = region.Top; y < region.Bottom; y++)
            for (var x = region.Left; x < region.Right; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }

    static int LowestInk(SKBitmap b)
    {
        for (var y = b.Height - 1; y >= 0; y--)
            for (var x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y) != SKColors.White) return y;
        return -1;
    }

    [Fact]
    public void Schritt_ZeichnetGefülltenKreisInAkzentfarbe()
    {
        var doc = Doc(new StepObject { Id = "s1", At = new(50, 50), Size = 32, Fill = "#1F5C3A", TextColor = "#FFFFFF" });
        var o = Render(White(100, 100), doc);
        Assert.Equal(Accent, o.GetPixel(50, 36)); // oberer Kreisrand
        Assert.Equal(SKColors.White, o.GetPixel(50, 20)); // außerhalb
    }

    [Fact]
    public void Schritt_ZeichnetDieZahlInTextfarbeZentriert()
    {
        var doc = Doc(new StepObject { Id = "s1", At = new(50, 50), Size = 32, Fill = "#1F5C3A", TextColor = "#FFFFFF" });
        var o = Render(White(100, 100), doc);
        Assert.True(CountNot(o, new SKRectI(42, 42, 59, 59), Accent) > 5, "Zahl in TextColor sichtbar");
        Assert.True(CountNot(o, new SKRectI(36, 38, 50, 62), Accent) > 0);
        Assert.True(CountNot(o, new SKRectI(50, 38, 64, 62), Accent) > 0);
    }

    [Fact]
    public void Schritt_NimmtDieAbgeleiteteZahl()
    {
        // Zwei Schritte, NumberingStart 4 -> der zweite zeigt "5".
        var two = Doc(
            new StepObject { Id = "a", At = new(40, 40), Size = 40 },
            new StepObject { Id = "b", At = new(120, 40), Size = 40 });
        two.NumberingStart = 4;
        var rendered = Render(White(200, 80), two);

        var asFive = Doc(new StepObject { Id = "b", At = new(120, 40), Size = 40 });
        asFive.NumberingStart = 5;
        var asFour = Doc(new StepObject { Id = "b", At = new(120, 40), Size = 40 });
        asFour.NumberingStart = 4;
        var region = new SKRectI(95, 15, 146, 66);

        Assert.True(SameRegion(rendered, Render(White(200, 80), asFive), region));
        Assert.False(SameRegion(rendered, Render(White(200, 80), asFour), region));
    }

    [Fact]
    public void Schritt_SchriftgrößeSkaliertMitSize()
    {
        var small = Render(White(200, 200), Doc(new StepObject { Id = "a", At = new(100, 100), Size = 24 }));
        var large = Render(White(200, 200), Doc(new StepObject { Id = "a", At = new(100, 100), Size = 96 }));
        var smallText = CountNot(small, new SKRectI(88, 88, 113, 113), Accent);
        var largeText = CountNot(large, new SKRectI(52, 52, 149, 149), Accent);
        Assert.True(largeText > smallText * 4);
    }

    [Fact]
    public void Hervorhebung_LässtDenUntergrundDurchscheinen()
    {
        var src = White(100, 100);
        src.Erase(new SKColor(0x40, 0x80, 0xC0));
        var doc = Doc(new HighlightObject { Bounds = new(20, 20, 50, 30), Color = "#FFFF00", Opacity = 0.5 });
        var o = Render(src, doc);
        var under = o.GetPixel(40, 30);
        Assert.NotEqual(new SKColor(0x40, 0x80, 0xC0), under);
        Assert.NotEqual(Yellow, under);
        Assert.True(under.Blue < 0xC0); // Multiply: Gelb (B=0) dunkelt den Blau-Kanal ab
        Assert.Equal(new SKColor(0x40, 0x80, 0xC0), o.GetPixel(10, 10));
    }

    [Fact]
    public void Hervorhebung_AufWeißErgibtDieMarkerfarbeAbgeschwächt()
    {
        var doc = Doc(new HighlightObject { Bounds = new(20, 20, 50, 30), Color = "#FFFF00", Opacity = 0.4 });
        var p = Render(White(100, 100), doc).GetPixel(40, 30);
        Assert.Equal(255, p.Red);
        Assert.Equal(255, p.Green);
        Assert.InRange((int)p.Blue, 140, 165); // 255 * (1 - 0.4)
    }

    [Fact]
    public void Sprechblase_ZeichnetZeigerZumTail()
    {
        var doc = Doc(new CalloutObject { Bounds = new(20, 10, 100, 40), Tail = new(70, 90), Fill = "#FFFF00", Width = 0 });
        var o = Render(White(160, 100), doc);
        Assert.Equal(Yellow, o.GetPixel(70, 60));   // im Zeiger
        Assert.Equal(SKColors.White, o.GetPixel(30, 70)); // daneben
        Assert.Equal(SKColors.White, o.GetPixel(110, 70));
        Assert.Equal(SKColors.White, o.GetPixel(70, 95)); // hinter der Spitze
        Assert.Equal(Yellow, o.GetPixel(30, 40));   // Körper
    }

    [Fact]
    public void Sprechblase_ZeichnetKeinenRahmenDurchDieBlase()
    {
        var doc = Doc(new CalloutObject
        {
            Bounds = new(20, 10, 100, 40), Tail = new(70, 90), Fill = "#FFFF00", Color = "#1F5C3A", Width = 3,
        });
        var o = Render(White(160, 100), doc);
        // Übergang Körper/Zeiger (unterer Körperrand bei y=50): nur Füllung, kein Rahmen.
        Assert.Equal(Yellow, o.GetPixel(70, 49));
        Assert.Equal(Yellow, o.GetPixel(70, 51));
        Assert.Equal(Accent, o.GetPixel(30, 50)); // Rahmen unter dem Körper, außerhalb des Zeigers
    }

    [Fact]
    public void Text_ZeichnetKeinenRahmenWennBorderColorNull()
    {
        var without = Render(White(200, 80), Doc(new TextObject { Bounds = new(10, 10, 150, 40), Text = "Hallo", BorderColor = null }));
        for (var x = 10; x < 160; x++)
        {
            Assert.Equal(SKColors.White, without.GetPixel(x, 10));
            Assert.Equal(SKColors.White, without.GetPixel(x, 49));
        }
        var with = Render(White(200, 80), Doc(new TextObject { Bounds = new(10, 10, 150, 40), Text = "Hallo", BorderColor = "#1F5C3A" }));
        Assert.Equal(Accent, with.GetPixel(80, 10));
    }

    [Fact]
    public void Text_MitHintergrund_FülltDieBounds()
    {
        var o = Render(White(200, 80), Doc(new TextObject { Bounds = new(10, 10, 150, 40), Text = "", Background = "#336699" }));
        Assert.Equal(new SKColor(0x33, 0x66, 0x99), o.GetPixel(80, 30));
        Assert.Equal(SKColors.White, o.GetPixel(5, 30));
    }

    [Fact]
    public void Text_ZeichnetDenTextInDerObjektfarbe()
    {
        var o = Render(White(200, 80), Doc(new TextObject { Bounds = new(10, 10, 150, 40), Text = "HHHH", Color = "#1F5C3A" }));
        Assert.True(CountNot(o, new SKRectI(10, 10, 160, 50), SKColors.White) > 20);
    }

    [Fact]
    public void Text_BrichtAmRechtenRandDerBoundsUm()
    {
        const string text = "Wort Wort Wort Wort Wort Wort Wort Wort";
        var narrow = Render(White(300, 300), Doc(new TextObject { Bounds = new(10, 10, 80, 250), Text = text }));
        var wide = Render(White(300, 300), Doc(new TextObject { Bounds = new(10, 10, 280, 250), Text = text }));
        Assert.Equal(0, CountNot(narrow, new SKRectI(91, 0, 300, 300), SKColors.White));
        Assert.True(LowestInk(narrow) > LowestInk(wide) + 20);
    }

    [Fact]
    public void Text_RespektiertExplizitenZeilenumbruch()
    {
        var one = Render(White(300, 200), Doc(new TextObject { Bounds = new(10, 10, 280, 150), Text = "AA BB" }));
        var two = Render(White(300, 200), Doc(new TextObject { Bounds = new(10, 10, 280, 150), Text = "AA\nBB" }));
        Assert.True(LowestInk(two) > LowestInk(one) + 10);
    }

    [Fact]
    public void ObjektOhneMaler_WirftStattIhnZuÜberspringen()
    {
        var renderer = new SkiaAnnotationRenderer(Array.Empty<IObjectPainter>());
        Assert.Throws<InvalidOperationException>(() =>
            renderer.Render(White(20, 20), Doc(new RectObject { Bounds = new(1, 1, 5, 5) })));
    }
}
