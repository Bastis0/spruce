using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Geometry;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

public class RegionRenderingTests
{
    static SKBitmap Render(SKBitmap src, AnnotationDocument doc) => new SkiaAnnotationRenderer().Render(src, doc);

    [Fact]
    public void Verpixeln_MachtEinenBereichEinfarbigBlockweise()
    {
        var o = Render(Checkerboard(100, 100, 1),
            Doc(new ObfuscateObject { Bounds = new(20, 20, 40, 40), Mode = ObfuscateMode.Pixelate, Strength = 10 }));
        for (var by = 0; by < 4; by++)
            for (var bx = 0; bx < 4; bx++)
            {
                var first = o.GetPixel(20 + bx * 10, 20 + by * 10);
                for (var y = 0; y < 10; y++)
                    for (var x = 0; x < 10; x++)
                        Assert.Equal(first, o.GetPixel(20 + bx * 10 + x, 20 + by * 10 + y));
            }
        // Das feine Schachbrett ist verschwunden: der Block ist nicht mehr schwarz oder weiß.
        Assert.NotEqual(SKColors.Black, o.GetPixel(25, 25));
        Assert.NotEqual(SKColors.White, o.GetPixel(25, 25));
    }

    [Fact]
    public void Verpixeln_LässtDenBereichDanebenUnberührt()
    {
        var src = Checkerboard(100, 100, 1);
        var o = Render(src, Doc(new ObfuscateObject { Bounds = new(20, 20, 40, 40), Strength = 10 }));
        foreach (var (x, y) in new[] { (19, 30), (60, 30), (30, 19), (30, 60), (5, 5), (80, 80) })
            Assert.Equal(src.GetPixel(x, y), o.GetPixel(x, y));
    }

    [Fact]
    public void Verpixeln_KlemmtAufDieBildgrenzenUndZeichnetNichtsAußerhalb()
    {
        var src = Checkerboard(50, 50, 1);
        var partly = Render(src, Doc(new ObfuscateObject { Bounds = new(30, 30, 100, 100), Strength = 10 }));
        Assert.Equal(50, partly.Width);
        // Der Teil im Bild (30..49) ist verpixelt: blockweise einfarbig und nicht mehr Schwarz/Weiß.
        var block = partly.GetPixel(32, 32);
        Assert.NotEqual(SKColors.Black, block);
        Assert.NotEqual(SKColors.White, block);
        for (var y = 30; y < 40; y++)
            for (var x = 30; x < 40; x++)
                Assert.Equal(block, partly.GetPixel(x, y));
        Assert.Equal(src.GetPixel(10, 10), partly.GetPixel(10, 10));
        var outside = Render(src, Doc(new ObfuscateObject { Bounds = new(200, 200, 40, 40), Strength = 10 }));
        for (var y = 0; y < 50; y++)
            for (var x = 0; x < 50; x++)
                Assert.Equal(src.GetPixel(x, y), outside.GetPixel(x, y));
    }

    [Fact]
    public void Weichzeichnen_ÄndertDenBereichOhneIhnEinfarbigZuMachen()
    {
        var src = Checkerboard(100, 100, 10);
        var o = Render(src, Doc(new ObfuscateObject { Bounds = new(20, 20, 60, 60), Mode = ObfuscateMode.Blur, Strength = 12 }));
        var distinct = new HashSet<SKColor>();
        var changed = 0;
        for (var y = 20; y < 80; y++)
            for (var x = 20; x < 80; x++)
            {
                distinct.Add(o.GetPixel(x, y));
                if (o.GetPixel(x, y) != src.GetPixel(x, y)) changed++;
            }
        Assert.True(changed > 500);
        Assert.True(distinct.Count > 3);
        Assert.Equal(src.GetPixel(10, 10), o.GetPixel(10, 10));
        Assert.Equal(src.GetPixel(90, 5), o.GetPixel(90, 5));
    }

    [Fact]
    public void Störer_DecktVollständigAb()
    {
        var o = Render(Checkerboard(100, 100, 1),
            Doc(new RedactObject { Bounds = new(20, 20, 40, 30), Fill = "#336699" }));
        for (var y = 20; y < 50; y++)
            for (var x = 20; x < 60; x++)
                Assert.Equal(new SKColor(0x33, 0x66, 0x99), o.GetPixel(x, y));
        Assert.NotEqual(new SKColor(0x33, 0x66, 0x99), o.GetPixel(19, 19));
    }

    [Fact]
    public void Lupe_ZeigtDenQuellbereichVergrößert()
    {
        var src = White(100, 100);
        src.SetPixel(12, 13, new SKColor(255, 0, 0));
        // Quelle (10,10,10,10) -> Ziel (50,50,40,40): Faktor 4; Pixel (12,13) -> Block x 58..61, y 62..65
        var o = Render(src, Doc(new MagnifierObject
        {
            SourceBounds = new(10, 10, 10, 10), TargetBounds = new(50, 50, 40, 40), Color = "#1F5C3A", Width = 2,
        }));
        Assert.Equal(new SKColor(255, 0, 0), o.GetPixel(59, 63));
        Assert.Equal(new SKColor(255, 0, 0), o.GetPixel(60, 64));
        Assert.Equal(SKColors.White, o.GetPixel(70, 63));
    }

    [Fact]
    public void Lupe_ZeichnetRahmenInObjektfarbeUmDasZiel()
    {
        var o = Render(White(100, 100), Doc(new MagnifierObject
        {
            SourceBounds = new(10, 10, 10, 10), TargetBounds = new(50, 50, 40, 40), Color = "#1F5C3A", Width = 4,
        }));
        Assert.Equal(new SKColor(0x1F, 0x5C, 0x3A), o.GetPixel(70, 50));
        Assert.Equal(new SKColor(0x1F, 0x5C, 0x3A), o.GetPixel(50, 70));
    }

    [Fact]
    public void Lupe_LiestAusDemQuellbildNichtAusBereitsGezeichnetem()
    {
        var doc = Doc(
            new RectObject { Bounds = new(10, 10, 10, 10), Fill = "#FF0000", Width = 0 },
            new MagnifierObject { SourceBounds = new(10, 10, 10, 10), TargetBounds = new(50, 50, 40, 40), Width = 2 });
        var o = Render(White(100, 100), doc);
        Assert.Equal(new SKColor(255, 0, 0), o.GetPixel(15, 15)); // das Rechteck selbst ist gezeichnet
        Assert.Equal(SKColors.White, o.GetPixel(70, 70));         // aber nicht in der Lupe
    }

    [Fact]
    public void Lupe_LiestAusDemZugeschnittenenQuellbild()
    {
        var src = White(200, 100);
        src.SetPixel(50, 40, new SKColor(0, 0, 255));
        var doc = Doc(new MagnifierObject { SourceBounds = new(0, 0, 10, 10), TargetBounds = new(60, 10, 20, 20), Width = 0 });
        doc.Crop = new CropRect(45, 35, 100, 60);
        // Bild (50,40) liegt im zugeschnittenen Bild bei (5,5) -> Zielblock x 70..71, y 20..21
        var o = Render(src, doc);
        Assert.Equal(new SKColor(0, 0, 255), o.GetPixel(71, 21));
    }

    [Fact]
    public void Verpixeln_LiestAusDemZugeschnittenenQuellbild()
    {
        var src = White(200, 100);
        for (var y = 0; y < 100; y++)
            for (var x = 100; x < 140; x++)
                src.SetPixel(x, y, SKColors.Black);
        var doc = Doc(new ObfuscateObject { Bounds = new(0, 0, 40, 40), Strength = 10 });
        doc.Crop = new CropRect(100, 0, 100, 100);
        var o = Render(src, doc);
        Assert.Equal(SKColors.Black, o.GetPixel(5, 5));
        Assert.Equal(SKColors.White, o.GetPixel(60, 5));
    }

    [Fact]
    public void Störer_IgnoriertDeckkraftUndSchatten()
    {
        var o = Render(Checkerboard(100, 100, 1),
            Doc(new RedactObject { Bounds = new(20, 20, 40, 30), Fill = "#336699", Opacity = 0.3, Shadow = true }));
        for (var y = 20; y < 50; y++)
            for (var x = 20; x < 60; x++)
                Assert.Equal(new SKColor(0x33, 0x66, 0x99), o.GetPixel(x, y));
    }

    static bool Identical(SKBitmap a, SKBitmap b)
    {
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
        return true;
    }

    [Fact]
    public void Verpixeln_IgnoriertDieDrehung()
    {
        AnnotationDocument D(double deg) => Doc(new ObfuscateObject { Bounds = new(20, 20, 40, 30), Strength = 10, RotationDegrees = deg });
        Assert.True(Identical(Render(Checkerboard(100, 100, 1), D(0)), Render(Checkerboard(100, 100, 1), D(45))));
    }

    [Fact]
    public void Störer_IgnoriertDieDrehung()
    {
        AnnotationDocument D(double deg) => Doc(new RedactObject { Bounds = new(20, 20, 40, 30), RotationDegrees = deg });
        Assert.True(Identical(Render(Checkerboard(100, 100, 1), D(0)), Render(Checkerboard(100, 100, 1), D(45))));
    }

    [Fact]
    public void Lupe_IgnoriertDieDrehung()
    {
        AnnotationDocument D(double deg) => Doc(new MagnifierObject
        {
            SourceBounds = new(10, 10, 10, 10), TargetBounds = new(50, 50, 40, 40), Width = 3, RotationDegrees = deg,
        });
        Assert.True(Identical(Render(Checkerboard(100, 100, 3), D(0)), Render(Checkerboard(100, 100, 3), D(45))));
    }
}
