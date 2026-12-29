using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

public sealed class FileManagerTests
{
    [Fact]
    public void Adresse_MitLeerzeichenRauteUndUmlaut() =>
        Assert.Equal("file:///home/a/Bilder%20f%C3%BCr%20mich/a%20%231%3F.png", FileManager.FileUri("/home/a/Bilder für mich/a #1?.png"));
}
