using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Editing;

public class EditSessionTests
{
    private static AnnotationDocument Doc() =>
        TestHelpers.Doc(new RectObject { Id = "a", Bounds = new Rect(0, 0, 10, 10) }, new RectObject { Id = "b", Bounds = new Rect(20, 0, 10, 10) });

    private static RectObject A(EditSession s) => (RectObject)s.Document.Objects.Single(o => o.Id == "a");

    private static void Move(EditSession s, double dx) => s.Mutate(d => ((RectObject)d.Objects[0]).Bounds = ((RectObject)d.Objects[0]).Bounds with { X = ((RectObject)d.Objects[0]).Bounds.X + dx });

    [Fact]
    public void Mutate_PushtDenSnapshotVorDerAenderung()
    {
        var s = new EditSession(Doc(), false);

        s.Mutate(d => d.Objects.RemoveAt(1));
        Assert.Single(s.Document.Objects);

        Assert.True(s.Undo());
        Assert.Equal(2, s.Document.Objects.Count);
    }

    [Fact]
    public void EineGeste_IstGenauEinUndoSchritt()
    {
        var s = new EditSession(Doc(), false);

        s.BeginGesture();
        for (var i = 0; i < 20; i++) Move(s, 1);
        s.EndGesture();

        Assert.Equal(20, A(s).Bounds.X);
        s.Undo();
        Assert.Equal(0, A(s).Bounds.X);
        Assert.False(s.CanUndo);
    }

    [Fact]
    public void KlickOhneZiehen_PushtNichts()
    {
        var s = new EditSession(Doc(), false);

        s.BeginGesture();
        s.EndGesture();

        Assert.False(s.CanUndo);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void ZweiGesten_SindZweiSchritte()
    {
        var s = new EditSession(Doc(), false);
        for (var g = 0; g < 2; g++)
        {
            s.BeginGesture();
            Move(s, 5);
            Move(s, 5);
            s.EndGesture();
        }

        s.Undo();
        Assert.Equal(10, A(s).Bounds.X);
        s.Undo();
        Assert.Equal(0, A(s).Bounds.X);
    }

    [Fact]
    public void IsDirty_IstErstNachMarkSavedFalsch()
    {
        var s = new EditSession(Doc(), false);
        Assert.False(s.IsDirty);

        Move(s, 1);
        Assert.True(s.IsDirty);

        s.MarkSaved();
        Assert.False(s.IsDirty);

        s.Undo();
        Assert.True(s.IsDirty);
    }

    [Fact]
    public void Schreibgeschuetzt_LehntJedeAenderungAb()
    {
        var s = new EditSession(Doc(), true);

        Assert.False(s.Mutate(d => d.Objects.Clear()));

        Assert.Equal(2, s.Document.Objects.Count);
        Assert.False(s.IsDirty);
        Assert.False(s.CanUndo);
        Assert.False(s.Undo());
    }

    [Fact]
    public void Zusammenfassen_GleicherSchluesselInnerhalbDesFensters_IstEinSchritt()
    {
        long now = 0;
        var s = new EditSession(Doc(), false, () => now);

        s.Mutate(d => d.Objects[0].Width = 5, "width");
        now = 400;
        s.Mutate(d => d.Objects[0].Width = 6, "width");
        now = 900;
        s.Mutate(d => d.Objects[0].Width = 7, "width");

        s.Undo();
        Assert.Equal(4, s.Document.Objects[0].Width);
        Assert.False(s.CanUndo);
    }

    [Fact]
    public void Zusammenfassen_NachAblaufDesFensters_IstEinNeuerSchritt()
    {
        long now = 0;
        var s = new EditSession(Doc(), false, () => now);

        s.Mutate(d => d.Objects[0].Width = 5, "width");
        now = EditSession.CoalesceMilliseconds + 1;
        s.Mutate(d => d.Objects[0].Width = 6, "width");

        s.Undo();
        Assert.Equal(5, s.Document.Objects[0].Width);
        Assert.True(s.CanUndo);
    }

    [Fact]
    public void Zusammenfassen_AndererSchluesselOderNeueAuswahl_BeginntNeuenSchritt()
    {
        long now = 0;
        var s = new EditSession(Doc(), false, () => now);

        s.Mutate(d => d.Objects[0].Width = 5, "width");
        s.Mutate(d => d.Objects[0].Opacity = 0.5, "opacity");
        s.Select(["a"]);
        s.Mutate(d => d.Objects[0].Opacity = 0.4, "opacity");

        s.Undo();
        Assert.Equal(0.5, s.Document.Objects[0].Opacity);
        s.Undo();
        Assert.Equal(1, s.Document.Objects[0].Opacity);
        s.Undo();
        Assert.Equal(4, s.Document.Objects[0].Width);
    }

    [Fact]
    public void Auswahl_ReinesAuswaehlenAendertNichts()
    {
        var s = new EditSession(Doc(), false);

        s.Select(["a"]);
        s.Toggle("b");
        s.SelectAll();

        Assert.False(s.IsDirty);
        Assert.False(s.CanUndo);
        Assert.Equal(["a", "b"], s.SelectedIds);
    }

    [Fact]
    public void Auswahl_GeloeschteObjekteVerschwindenAusDerAuswahl()
    {
        var s = new EditSession(Doc(), false);
        s.SelectAll();

        s.Mutate(d => d.Objects.RemoveAt(0));

        Assert.Equal(["b"], s.SelectedIds);
    }

    [Fact]
    public void Auswahl_UnbekannteIdsWerdenIgnoriert()
    {
        var s = new EditSession(Doc(), false);

        Assert.False(s.Select(["x"]));
        Assert.Empty(s.SelectedIds);
    }
}

public class EditSessionCancelGestureTests
{
    private static AnnotationDocument Doc() =>
        TestHelpers.Doc(new RectObject { Id = "a", Bounds = new Rect(0, 0, 10, 10) });

    [Fact]
    public void CancelGesture_StelltDenAusgangszustandHer_OhneUndoOderRedoSchritt()
    {
        var s = new EditSession(Doc(), false);

        s.BeginGesture();
        s.Mutate(d => d.Objects.Add(new RectObject { Id = "new", Bounds = new Rect(5, 5, 5, 5) }));
        s.Mutate(d => d.Objects.OfType<RectObject>().Single(o => o.Id == "new").Bounds = new Rect(5, 5, 50, 50));
        s.CancelGesture();

        Assert.Equal(["a"], s.Document.Objects.Select(o => o.Id));
        Assert.False(s.CanUndo);
        Assert.False(s.CanRedo);
        Assert.False(s.IsDirty);
    }

    [Fact]
    public void CancelGesture_LaesstEinenFrueherenUndoSchrittUnberuehrt()
    {
        var s = new EditSession(Doc(), false);
        s.Mutate(d => d.Objects.RemoveAt(0));

        s.BeginGesture();
        s.Mutate(d => d.Objects.Add(new RectObject { Id = "x" }));
        s.CancelGesture();

        Assert.Empty(s.Document.Objects);
        Assert.True(s.IsDirty);
        Assert.True(s.Undo());
        Assert.Single(s.Document.Objects);
        Assert.False(s.CanUndo);
    }

    [Fact]
    public void CancelGesture_OhneAenderung_UndAusserhalbEinerGeste_TutNichts()
    {
        var s = new EditSession(Doc(), false);
        s.CancelGesture();
        s.BeginGesture();
        s.CancelGesture();

        Assert.False(s.CanUndo);
        Assert.False(s.IsDirty);
        Assert.Single(s.Document.Objects);
    }

    [Fact]
    public void CancelGesture_ZerstoertDieRedoHistorieNicht()
    {
        var s = new EditSession(Doc(), false);
        s.Mutate(d => d.Objects.Add(new RectObject { Id = "kept" }));
        s.Undo();
        Assert.True(s.CanRedo);

        s.BeginGesture();
        s.Mutate(d => d.Objects.Add(new RectObject { Id = "aborted" })); // this drops the redo branch ...
        s.CancelGesture();

        Assert.True(s.CanRedo); // ... which the cancel must bring back
        Assert.True(s.Redo());
        Assert.Equal(["a", "kept"], s.Document.Objects.Select(o => o.Id));
    }

    [Fact]
    public void NachCancelGesture_IstEineNeueGesteWiederEinSchritt()
    {
        var s = new EditSession(Doc(), false);
        s.BeginGesture();
        s.Mutate(d => d.Objects.Clear());
        s.CancelGesture();

        s.BeginGesture();
        s.Mutate(d => d.Objects.Add(new RectObject { Id = "b" }));
        s.EndGesture();

        s.Undo();
        Assert.Equal(["a"], s.Document.Objects.Select(o => o.Id));
        Assert.False(s.CanUndo);
    }
}
