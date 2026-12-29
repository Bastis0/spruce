using SkiaSharp;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using Spruce.Linux.Editor;
using Spruce.Linux.Editor.Tools;

namespace Spruce.Linux.Tests;

/// <summary>Opening a capture whose sidecar cannot be read (A2).</summary>
public sealed class EditorLoadTests : IDisposable
{
    private readonly string root = TempDirectory.NewPath("spruce-load");
    private readonly PathLayout layout;
    private readonly WorkspaceStore store;
    private readonly string id;

    public EditorLoadTests()
    {
        layout = new PathLayout(root);
        store = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace);
        using var original = new SKBitmap(40, 30);
        id = store.Add(original, DateTimeOffset.Now);
        var doc = store.GetOrCreateSidecar(id);
        using var flattened = new SKBitmap(64, 48); // the edited picture differs from the original (e.g. a frame effect)
        store.SaveEdited(id, doc, flattened);
    }

    public void Dispose()
    {
        TempDirectory.Delete(root);
    }

    private EditorViewModel Load() =>
        EditorViewModel.Load(layout, WorkspaceRegistry.DefaultWorkspace, id, new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));

    [Fact]
    public void UnlesbaresJson_ZeigtDasFertigeBild_NichtDasOriginal()
    {
        File.WriteAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), "{ kaputt");

        using var vm = Load();

        Assert.True(vm.IsReadOnly);
        Assert.Equal(64, vm.ImageWidth); // the flattened workspace PNG, so Copy/Übernehmen hand out the annotated picture
        Assert.Equal("{ kaputt", File.ReadAllText(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id)));
    }

    [Fact]
    public void GesperrtesJson_OeffnetSchreibgeschuetztMitGrund_StattZuScheitern()
    {
        using var locked = new FileStream(layout.SidecarPath(WorkspaceRegistry.DefaultWorkspace, id), FileMode.Open, FileAccess.Read, FileShare.None);

        using var vm = Load();

        Assert.True(vm.IsReadOnly);
        Assert.False(string.IsNullOrEmpty(vm.ReadOnlyReason));
        Assert.Equal(64, vm.ImageWidth);
    }
}

/// <summary>The wording of the read-only fallback.</summary>
public sealed class EditorReasonTests
{
    [Fact]
    public void LeseGrund_NennenDieRichtigeUrsache()
    {
        var io = new IOException("gesperrt");
        Assert.StartsWith("Die Annotationsdatei ist nicht zugänglich", EditorViewModel.LoadFailureReason(io, sidecarExists: true));
        var created = EditorViewModel.LoadFailureReason(io, sidecarExists: false);
        Assert.StartsWith("Der Spruce-Ordner ist schreibgeschützt oder eine Datei ist gesperrt – Anzeige nur zum Lesen", created);
        Assert.DoesNotContain("Annotationsdatei", created);
    }
}
