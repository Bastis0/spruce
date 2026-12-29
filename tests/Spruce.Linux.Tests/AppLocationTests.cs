namespace Spruce.Linux.Tests;

public sealed class AppLocationTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-linux-").FullName;

    public void Dispose() => Directory.Delete(temp, recursive: true);

    [Fact]
    public void Appimage_DatenNebenDerDatei()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp, "a b", "Ü")).FullName;
        var image = Path.Combine(folder, "Spruce.AppImage");
        File.WriteAllText(image, "");

        Assert.Equal(folder, AppLocation.ProgramDirectory(image, Path.Combine(temp, "mount", "usr", "bin")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void OhneAppimage_Basisordner(string? appImage)
    {
        // AppContext.BaseDirectory ends with a separator
        Assert.Equal(temp, AppLocation.ProgramDirectory(appImage, temp + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Symlink_ZaehltDasZiel()
    {
        if (OperatingSystem.IsWindows()) return; // creating links needs a privilege there
        var links = Directory.CreateDirectory(Path.Combine(temp, "links")).FullName;
        var real = Directory.CreateDirectory(Path.Combine(temp, "real")).FullName;
        File.WriteAllText(Path.Combine(real, "Spruce.AppImage"), "");
        var link = Path.Combine(links, "spruce");
        File.CreateSymbolicLink(link, Path.Combine(real, "Spruce.AppImage"));

        Assert.Equal(real, AppLocation.ProgramDirectory(link, "/x"));
    }

    [Fact]
    public void Relativ_WirdAbsolut()
    {
        Assert.Equal(Directory.GetCurrentDirectory(), AppLocation.ProgramDirectory("Spruce.AppImage", "/x"));
    }

    [Fact]
    public void Beschreibbar_UndHinterlaesstNichts()
    {
        Assert.True(AppLocation.IsWritable(temp));
        Assert.Empty(Directory.GetFileSystemEntries(temp));
    }

    [Fact]
    public void NurLesbar_IstNichtBeschreibbar()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = Directory.CreateDirectory(Path.Combine(temp, "nurlesen")).FullName;
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try { Assert.False(AppLocation.IsWritable(folder)); }
        finally { File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }
}
