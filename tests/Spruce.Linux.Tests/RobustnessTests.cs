using Spruce.Linux.Platform;

namespace Spruce.Linux.Tests;

/// <summary>Findings of the review of phases 1 and 2: nothing secondary may stop capturing or the program.</summary>
public sealed class RobustnessTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("spruce-robust-").FullName;

    public void Dispose()
    {
        foreach (var directory in Directory.GetDirectories(temp, "*", SearchOption.AllDirectories))
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(temp, recursive: true);
    }

    private sealed class DeadTerminal : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void WriteLine(string? value) => throw new IOException("Input/output error");
    }

    [Fact]
    public void Protokoll_OhneTerminal_SchreibtTrotzdemInDieDatei()
    {
        var file = Path.Combine(temp, "spruce.log");
        var previous = Console.Error;
        Console.SetError(new DeadTerminal());
        try
        {
            AppLog.Open(file);
            AppLog.Write("noch da");
        }
        finally
        {
            Console.SetError(previous);
        }

        Assert.Contains("noch da", File.ReadAllText(file));
    }

    [Fact]
    public void NichtSchreibbareStartdatei_WirdProtokolliert_StattDenStartAbzubrechen()
    {
        if (OperatingSystem.IsWindows()) return;
        var apps = Path.Combine(temp, "applications");
        DesktopEntry.Install(apps, "/alt/Spruce.AppImage");
        File.SetUnixFileMode(Path.Combine(apps, "de.mertinkat.spruce.desktop"), UnixFileMode.UserRead);

        Assert.False(DesktopEntry.RepairIfStale(apps, "/neu/Spruce.AppImage"));
    }

    [Theory]
    [InlineData(false, true)] // this attempt wrote the file: take everything back
    [InlineData(true, false)] // a working set-up existed: a cancelled second attempt must not remove it
    public async Task AbgelehntesEinrichten_NimmtNurZurueck_WasEsSelbstAngelegtHat(bool existed, bool removed)
    {
        var binds = 0;
        var removals = 0;

        var trigger = await GlobalHotkeys.SetUpAsync(existed, () => { },
            () => { binds++; return Task.FromResult<string?>(null); },
            () => { removals++; return Task.CompletedTask; },
            () => Task.CompletedTask);

        Assert.Null(trigger);
        Assert.Equal(removed ? 1 : 0, removals);
        Assert.Equal(existed ? 2 : 1, binds); // the old keys are bound again
    }
}
