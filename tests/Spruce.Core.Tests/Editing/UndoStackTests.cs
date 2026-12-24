using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Editing;

public class UndoStackTests
{
    private static AnnotationDocument DocWithRects(int count)
    {
        var doc = new AnnotationDocument();
        for (var i = 0; i < count; i++)
            doc.Objects.Add(new RectObject { Id = $"r{i}", Bounds = new Rect(i, i, 10, 10) });
        return doc;
    }

    [Fact]
    public void NachPushUndUndo_IstDerVorherigeStandDa()
    {
        var stack = new UndoStack();
        stack.Push(DocWithRects(1));
        var current = DocWithRects(2);

        var restored = stack.Undo(current);

        Assert.Single(restored.Objects);
        Assert.Equal("r0", restored.Objects[0].Id);
    }

    [Fact]
    public void Push_KopiertDasDokument_SpaetereAenderungenWirkenNichtZurueck()
    {
        var stack = new UndoStack();
        var doc = DocWithRects(1);
        stack.Push(doc);
        doc.Objects.Add(new RectObject { Id = "neu" });
        ((RectObject)doc.Objects[0]).Bounds = new Rect(99, 99, 1, 1);

        var restored = stack.Undo(doc);

        Assert.Single(restored.Objects);
        Assert.Equal(new Rect(0, 0, 10, 10), ((RectObject)restored.Objects[0]).Bounds);
    }

    [Fact]
    public void Redo_NachUndo_StelltWiederHer()
    {
        var stack = new UndoStack();
        stack.Push(DocWithRects(1));
        var current = DocWithRects(2);

        var undone = stack.Undo(current);
        Assert.True(stack.CanRedo);
        var redone = stack.Redo(undone);

        Assert.Equal(2, redone.Objects.Count);
        Assert.False(stack.CanRedo);
        Assert.True(stack.CanUndo);
    }

    [Fact]
    public void NeuerPush_VerwirftDenRedoZweig()
    {
        var stack = new UndoStack();
        stack.Push(DocWithRects(1));
        stack.Undo(DocWithRects(2));
        Assert.True(stack.CanRedo);

        stack.Push(DocWithRects(3));

        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void OhneSchritte_CanUndoIstFalsch()
    {
        var stack = new UndoStack();

        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void TiefeIstBegrenztAuf50()
    {
        var stack = new UndoStack();
        for (var i = 0; i < 60; i++) stack.Push(DocWithRects(i));

        var current = DocWithRects(60);
        var steps = 0;
        while (stack.CanUndo)
        {
            current = stack.Undo(current);
            steps++;
        }

        Assert.Equal(50, steps);
        Assert.Equal(10, current.Objects.Count); // snapshots 0..9 fell off, 10 is the oldest one kept
    }

    [Fact]
    public void Undo_ErhaeltAlleDokumentfelder()
    {
        var stack = new UndoStack();
        var before = new AnnotationDocument { Source = "x.src.png", Crop = new CropRect(1, 2, 3, 4), NumberingStart = 7 };
        before.Effects.Shadow = true;
        before.Objects.Add(new CalloutObject { Id = "c", Text = "Hallo", Tail = new Point(5, 6) });
        stack.Push(before);

        var restored = stack.Undo(new AnnotationDocument());

        Assert.Equal("x.src.png", restored.Source);
        Assert.Equal(new CropRect(1, 2, 3, 4), restored.Crop);
        Assert.Equal(7, restored.NumberingStart);
        Assert.True(restored.Effects.Shadow);
        Assert.Equal("Hallo", ((CalloutObject)restored.Objects[0]).Text);
    }

    [Fact]
    public void Clear_LeertBeideZweige()
    {
        var stack = new UndoStack();
        stack.Push(DocWithRects(1));
        stack.Undo(DocWithRects(2));

        stack.Clear();

        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
    }
}
