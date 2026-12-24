using SkiaSharp;
using Spruce.Core.Imaging;

namespace Spruce.Core.Tests.Imaging;

public class JpegExporterTests
{
    [Fact]
    public void Encode_LiefertJpegDaten()
    {
        using var bmp = TestHelpers.White(16, 16);

        var bytes = JpegExporter.Encode(bmp);

        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xD8, bytes[1]);
    }

    [Fact]
    public void Encode_TransparenteFlaechenWerdenWeiss()
    {
        using var bmp = new SKBitmap(new SKImageInfo(8, 8, SKColorType.Rgba8888, SKAlphaType.Premul));
        bmp.Erase(SKColors.Transparent);

        using var decoded = SKBitmap.Decode(JpegExporter.Encode(bmp));

        var pixel = decoded.GetPixel(4, 4);
        Assert.True(pixel.Red > 250 && pixel.Green > 250 && pixel.Blue > 250, pixel.ToString());
    }

    [Fact]
    public void Write_SchreibtDatei_OhneTempReste()
    {
        var dir = TempDirectory.NewPath("spruce");
        var path = Path.Combine(dir, "out.jpg");
        try
        {
            JpegExporter.Write(TestHelpers.White(8, 8), path);
            JpegExporter.Write(TestHelpers.White(8, 8), path); // overwrite

            Assert.Single(Directory.GetFiles(dir));
            Assert.NotNull(SKBitmap.Decode(path));
        }
        finally { TempDirectory.Delete(dir); }
    }
}
