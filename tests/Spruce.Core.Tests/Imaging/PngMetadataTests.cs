using SkiaSharp;
using Spruce.Core.Imaging;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Imaging;

public class PngMetadataTests
{
    static byte[] Png(SKBitmap bmp)
    {
        using var image = SKImage.FromBitmap(bmp);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Returns chunk types in file order.</summary>
    static List<string> ChunkTypes(byte[] png)
    {
        var types = new List<string>();
        var pos = 8;
        while (pos + 8 <= png.Length)
        {
            var len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
            types.Add(System.Text.Encoding.ASCII.GetString(png, pos + 4, 4));
            pos += 12 + len;
        }
        return types;
    }

    [Fact]
    public void SetDpi96_SchreibtPhysChunkMit3780ProMeter()
    {
        var png = Png(White(10, 10));
        var result = PngMetadata.SetDpi(png, 96);
        Assert.Equal(96, PngMetadata.ReadDpi(result));
        Assert.Contains("pHYs", ChunkTypes(result));
        var pos = result.AsSpan().IndexOf("pHYs"u8) + 4;
        var ppm = (result[pos] << 24) | (result[pos + 1] << 16) | (result[pos + 2] << 8) | result[pos + 3];
        Assert.Equal(3780, ppm);
        Assert.Equal(1, result[pos + 8]);
    }

    [Fact]
    public void ReadDpi_OhnePhysChunk_GibtNull() => Assert.Null(PngMetadata.ReadDpi(Png(White(4, 4))));

    [Fact]
    public void SetDpi_LiegtVorDemErstenIdatChunk()
    {
        var types = ChunkTypes(PngMetadata.SetDpi(Png(White(10, 10)), 96));
        Assert.True(types.IndexOf("pHYs") < types.IndexOf("IDAT"));
        Assert.Equal("IHDR", types[0]);
        Assert.Equal("IEND", types[^1]);
    }

    [Fact]
    public void SetDpi_ZweimalAufgerufen_ErzeugtNurEinenPhysChunk()
    {
        var twice = PngMetadata.SetDpi(PngMetadata.SetDpi(Png(White(10, 10)), 96), 300);
        Assert.Single(ChunkTypes(twice), "pHYs");
        Assert.Equal(300, PngMetadata.ReadDpi(twice));
    }

    [Fact]
    public void SetDpi_LässtDiePixelUnverändert()
    {
        var original = Checkerboard(16, 16, 4);
        var result = PngMetadata.SetDpi(Png(original), 96);
        using var decoded = SKBitmap.Decode(result);
        Assert.Equal(16, decoded.Width);
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
                Assert.Equal(original.GetPixel(x, y), decoded.GetPixel(x, y));
    }

    [Fact]
    public void SetDpi_KeinPng_WirftArgumentException() =>
        Assert.Throws<ArgumentException>(() => PngMetadata.SetDpi(new byte[] { 1, 2, 3 }, 96));
}
