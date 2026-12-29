using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.Linux.Tests;

/// <summary>At start the active workspace must be one that exists, as on Windows.</summary>
public sealed class SharedSettingsTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-shared");
    private readonly PathLayout layout;

    public SharedSettingsTests() => layout = new PathLayout(root);

    public void Dispose() => TempDirectory.Delete(root);

    private string Start(string configured, params string[] folders)
    {
        foreach (var folder in folders) layout.EnsureWorkspace(folder);
        var store = new SettingsStore(layout);
        var before = store.Load();
        before.ActiveWorkspace = configured;
        store.Save(before);

        new SharedSettings(new SettingsStore(layout)).EnsureActiveWorkspace(layout);
        return new SettingsStore(layout).Load().ActiveWorkspace;
    }

    [Fact]
    public void UmbenannterArbeitsbereich_WirdStandard_UndNichtNeuAngelegt()
    {
        Assert.Equal("Standard", Start("Projekt", "Projekt alt"));
        Assert.False(Directory.Exists(layout.WorkspaceDir("Projekt")));
        Assert.True(Directory.Exists(layout.WorkspaceDir("Standard")));
    }

    [Fact]
    public void Vorhandener_Bleibt_UndNurAndereSchreibweiseWirdUebernommen()
    {
        Assert.Equal("Kunde", Start("Kunde", "Kunde", "kunde"));
        Assert.Equal("Projekt", Start("projekt", "Projekt"));
    }
}
