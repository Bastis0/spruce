using Avalonia.Input;
using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Storage;
using Spruce.Linux.Editor;
using Spruce.Linux.Editor.Tools;

namespace Spruce.Linux.Tests;

public sealed class EditorKeysTests : IDisposable
{
    private sealed class View : IEditorView
    {
        public List<string> Calls { get; } = [];
        public bool IsToolGestureActive { get; set; }
        public bool SpaceHeld { get; set; }
        public bool IsTextEditing { get; set; }
        public bool CancelToolGesture() => false;
        public void Run(EditorCommand command) => Calls.Add(command.ToString());
        public void Escape() => Calls.Add("escape");
    }

    private readonly string root = TempDirectory.NewPath("spruce-keys");
    private readonly EditorViewModel vm;
    private readonly View view = new();

    public EditorKeysTests()
    {
        var layout = new PathLayout(root);
        using var original = new SKBitmap(40, 30);
        var id = new WorkspaceStore(layout, WorkspaceRegistry.DefaultWorkspace).Add(original, DateTimeOffset.Now);
        vm = EditorViewModel.Load(layout, WorkspaceRegistry.DefaultWorkspace, id,
            new ToolDefaults("#1F5C3A", 4, ToolRegistry.PrototypeFactories()));
    }

    public void Dispose()
    {
        vm.Dispose();
        TempDirectory.Delete(root);
    }

    private bool Press(Key key, KeyModifiers modifiers = KeyModifiers.None, bool typing = false) =>
        EditorKeys.Handle(vm, view, key, modifiers, typing);

    [Theory]
    [InlineData(Key.A)]
    [InlineData(Key.C)]
    [InlineData(Key.F)]
    [InlineData(Key.Delete)]
    [InlineData(Key.Escape)]
    public void BeimTippen_WaehltKeineTasteEinWerkzeug(Key key)
    {
        Assert.False(Press(key, typing: true));

        Assert.Equal("select", vm.ActiveTool.Id);
        Assert.Null(vm.CanvasMode);
        Assert.Empty(view.Calls);
    }

    [Fact]
    public void BeimTippen_GehtSpeichernTrotzdem()
    {
        Assert.True(Press(Key.S, KeyModifiers.Control, typing: true));

        Assert.Equal(["Save"], view.Calls);
    }

    [Fact]
    public void StrgEingabe_InDerTexteingabe_GehoertDemText_NichtDemFenster()
    {
        view.IsTextEditing = true;

        Assert.False(Press(Key.Enter, KeyModifiers.Control, typing: true));

        Assert.Empty(view.Calls);
    }

    [Fact]
    public void Buchstabe_WaehltDasWerkzeug_NichtMitAlt()
    {
        var arrow = vm.Tools.First(t => t.Id == "arrow");

        Assert.False(Press(arrow.Shortcut, KeyModifiers.Alt));
        Assert.True(Press(arrow.Shortcut));

        Assert.Same(arrow, vm.ActiveTool);
    }

    [Fact]
    public void Pfeiltasten_SchiebenDieAuswahl_MitUmschaltZehnPunkte()
    {
        vm.Mutate(d => d.Objects.Add(new RectObject { Id = "r", Bounds = new Spruce.Core.Geometry.Rect(5, 5, 10, 10) }));
        vm.Select(["r"]);

        Press(Key.Right);
        Press(Key.Down, KeyModifiers.Shift);

        var rect = (RectObject)vm.Document.Objects[0];
        Assert.Equal((6, 15), (rect.Bounds.X, rect.Bounds.Y));
    }

    [Fact]
    public void Zuschnitt_HaeltBuchstabenFern()
    {
        vm.BeginCrop();

        Assert.True(Press(Key.A));
        Assert.Equal("select", vm.ActiveTool.Id);
        Assert.True(Press(Key.Escape));
        Assert.Null(vm.CanvasMode);
    }
}
