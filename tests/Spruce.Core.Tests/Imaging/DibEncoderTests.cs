using SkiaSharp;
using Spruce.Core.Imaging;
using Xunit;

namespace Spruce.Core.Tests.Imaging;

public class DibEncoderTests
{
    private static SKBitmap TwoRows()
    {
        // 2x2: top row red / green, bottom row blue / white, all opaque.
        var bmp = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Rgba8888, SKAlphaType.Premul));
        bmp.SetPixel(0, 0, new SKColor(255, 0, 0));
        bmp.SetPixel(1, 0, new SKColor(0, 255, 0));
        bmp.SetPixel(0, 1, new SKColor(0, 0, 255));
        bmp.SetPixel(1, 1, new SKColor(255, 255, 255));
        return bmp;
    }

    private static SKBitmap SingleHalfTransparentRed()
    {
        var bmp = new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul));
        bmp.Erase(new SKColor(255, 0, 0, 128));
        return bmp;
    }

    [Fact]
    public void ToDibV5_BeginntMitBitmapV5HeaderGröße124()
    {
        using var bmp = TwoRows();
        var dib = DibEncoder.ToDibV5(bmp);

        Assert.Equal(124, BitConverter.ToInt32(dib, 0));
        Assert.Equal(2, BitConverter.ToInt32(dib, 4));   // width
        Assert.Equal(2, BitConverter.ToInt32(dib, 8));   // height, positive = bottom-up
        Assert.Equal(32, BitConverter.ToInt16(dib, 14)); // bit count
        Assert.Equal(3, BitConverter.ToInt32(dib, 16));  // BI_BITFIELDS
        Assert.Equal(3780, BitConverter.ToInt32(dib, 24));
        Assert.Equal(3780, BitConverter.ToInt32(dib, 28));
        Assert.Equal(0x00FF0000u, BitConverter.ToUInt32(dib, 40));
        Assert.Equal(0x0000FF00u, BitConverter.ToUInt32(dib, 44));
        Assert.Equal(0x000000FFu, BitConverter.ToUInt32(dib, 48));
        Assert.Equal(0xFF000000u, BitConverter.ToUInt32(dib, 52));
        Assert.Equal(0x73524742u, BitConverter.ToUInt32(dib, 56)); // LCS_sRGB
        Assert.Equal(124 + 2 * 2 * 4, dib.Length);
    }

    [Fact]
    public void ToDibV5_IstVonUntenNachObenGespeichert()
    {
        using var bmp = TwoRows();
        var dib = DibEncoder.ToDibV5(bmp);

        // First stored pixel is the bottom-left one (blue), BGRA order.
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, dib[124..128]);
        // Last stored pixel is the top-right one (green).
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, dib[^4..]);
    }

    [Fact]
    public void ToDibV5_ErhältDenAlphakanal()
    {
        using var bmp = SingleHalfTransparentRed();
        var dib = DibEncoder.ToDibV5(bmp);

        // Straight alpha: colour stays full red, alpha stays 128.
        Assert.Equal(128, dib[127]);
        Assert.Equal(255, dib[126]);
        Assert.Equal(0, dib[125]);
        Assert.Equal(0, dib[124]);
    }

    [Fact]
    public void ToDib_ZiehtTransparenzAufDieHintergrundfarbeAuf()
    {
        using var bmp = SingleHalfTransparentRed();
        var dib = DibEncoder.ToDib(bmp, SKColors.White);

        Assert.Equal(40, BitConverter.ToInt32(dib, 0));
        Assert.Equal(24, BitConverter.ToInt16(dib, 14));
        Assert.Equal(0, BitConverter.ToInt32(dib, 16));
        Assert.Equal(3780, BitConverter.ToInt32(dib, 24));
        // 1 pixel row is padded from 3 to 4 bytes.
        Assert.Equal(40 + 4, dib.Length);
        // Pink, not red: B and G near 127, R 255.
        Assert.InRange(dib[40], 126, 128);
        Assert.InRange(dib[41], 126, 128);
        Assert.Equal(255, dib[42]);
    }

    [Fact]
    public void ToDib_PolstertZeilenAuf4ByteUndSpeichertVonUntenNachOben()
    {
        using var bmp = TwoRows();
        var dib = DibEncoder.ToDib(bmp, SKColors.White);

        Assert.Equal(40 + 2 * 8, dib.Length); // 2 px * 3 = 6 -> 8 per row
        Assert.Equal(new byte[] { 255, 0, 0 }, dib[40..43]); // bottom-left blue as BGR
    }
}
