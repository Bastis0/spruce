using Spruce.Linux.Info;

namespace Spruce.Linux.Tests.Info;

public class AppInfoTests
{
    [Fact]
    public void Info_NenntNameAutorUndLizenz()
    {
        Assert.Equal("Spruce", AppInfo.Name);
        Assert.Contains("Bastian Mertinkat", AppInfo.Copyright);
        Assert.Contains("GPL-3.0", AppInfo.LicenseName);
    }

    [Fact]
    public void Version_HatDreiStellen_UndIstNichtDerVorgabewert()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", AppInfo.Version);
        Assert.NotEqual("1.0.0", AppInfo.Version); // the SDK default when <Version> is missing
    }
}
