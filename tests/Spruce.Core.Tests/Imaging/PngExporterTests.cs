using Spruce.Core.Imaging;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Imaging;

public class PngExporterTests
{
    [Fact]
    public void Encode_StandardDpi_Liest96Zurück() =>
        Assert.Equal(96, PngMetadata.ReadDpi(PngExporter.Encode(White(8, 8))));

    [Fact]
    public void Write_SchreibtDateiMit96DpiUndLegtOrdnerAn()
    {
        var dir = TempDirectory.NewPath("spruce");
        var path = Path.Combine(dir, "sub", "out.png");
        try
        {
            PngExporter.Write(White(8, 8), path);
            Assert.Equal(96, PngMetadata.ReadDpi(File.ReadAllBytes(path)));
            PngExporter.Write(White(8, 8), path); // overwrite
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
        }
        finally { TempDirectory.Delete(dir); }
    }
}
