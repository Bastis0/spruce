using SkiaSharp;
using Spruce.Core.Rendering;

namespace Spruce.Core.Tests.Rendering;

public class PixelColorTests
{
    private static SKBitmap Bitmap(SKColorType type, SKAlphaType alpha)
    {
        var bmp = new SKBitmap(new SKImageInfo(4, 3, type, alpha));
        bmp.Erase(SKColors.White);
        bmp.SetPixel(1, 2, new SKColor(0x1F, 0x5C, 0x3A));
        return bmp;
    }

    [Theory]
    [InlineData(SKColorType.Rgba8888)]
    [InlineData(SKColorType.Bgra8888)]
    public void HexAt_LiefertGrossgeschriebenenHexwert(SKColorType type)
    {
        using var bmp = Bitmap(type, SKAlphaType.Premul);

        Assert.Equal("#1F5C3A", PixelColor.HexAt(bmp, 1, 2));
        Assert.Equal("#FFFFFF", PixelColor.HexAt(bmp, 0, 0));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(4, 0)]
    [InlineData(0, 3)]
    public void HexAt_AusserhalbDesBildes_LiefertNull(int x, int y)
    {
        using var bmp = Bitmap(SKColorType.Rgba8888, SKAlphaType.Premul);

        Assert.Null(PixelColor.HexAt(bmp, x, y));
    }

    [Fact]
    public void HexAt_HalbtransparentesPixel_LiefertDieUnverdunkelteFarbe()
    {
        using var bmp = new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.SetPixel(0, 0, new SKColor(0x20, 0x40, 0x80, 0x80));

        Assert.Equal("#204080", PixelColor.HexAt(bmp, 0, 0));
    }

    [Fact]
    public void ToHex_FormatiertDreiKanaele() => Assert.Equal("#0A0B0C", PixelColor.ToHex(10, 11, 12));
}
