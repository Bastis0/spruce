using Spruce.Core.Annotations;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Annotations;

public class StepNumberingTests
{
    private static AnnotationDocument Doc(int start, params string[] stepIds)
    {
        var doc = new AnnotationDocument { NumberingStart = start };
        foreach (var id in stepIds)
            doc.Objects.Add(new StepObject { Id = id });
        return doc;
    }

    [Fact]
    public void ZähltAbStartwertInReihenfolge()
    {
        var doc = Doc(start: 1, "s1", "s2", "s3");
        var n = StepNumbering.Assign(doc);
        Assert.Equal(new[] { 1, 2, 3 }, new[] { n["s1"], n["s2"], n["s3"] });
    }

    [Fact]
    public void Startwert4_BeginntBei4()
    {
        var n = StepNumbering.Assign(Doc(start: 4, "s1", "s2"));
        Assert.Equal(4, n["s1"]);
        Assert.Equal(5, n["s2"]);
    }

    [Fact]
    public void NachLöschen_SchließtSichDieLücke()
    {
        var doc = Doc(start: 1, "s1", "s2", "s3", "s4", "s5");
        doc.Objects.RemoveAll(o => o.Id == "s2");
        var n = StepNumbering.Assign(doc);
        Assert.Equal(new[] { 1, 2, 3, 4 }, new[] { n["s1"], n["s3"], n["s4"], n["s5"] });
    }

    [Fact]
    public void NachLöschen_MitStartwert4_SchließtSichDieLückeEbenso()
    {
        var doc = Doc(start: 4, "s1", "s2", "s3");
        doc.Objects.RemoveAll(o => o.Id == "s1");
        var n = StepNumbering.Assign(doc);
        Assert.Equal(4, n["s2"]);
        Assert.Equal(5, n["s3"]);
    }

    [Fact]
    public void EinfügenInDerMitte_SchiebtNachfolgerWeiter()
    {
        var doc = Doc(start: 1, "s1", "s2");
        doc.Objects.Insert(1, new StepObject { Id = "s_neu" });
        var n = StepNumbering.Assign(doc);
        Assert.Equal(1, n["s1"]);
        Assert.Equal(2, n["s_neu"]);
        Assert.Equal(3, n["s2"]);
    }

    [Fact]
    public void WeiterMit_SetztDieZaehlungFort_AuchMehrfach()
    {
        var doc = Doc(start: 1, "s1", "s2", "s3", "s4", "s5", "s6");
        ((StepObject)doc.Objects[3]).ContinueAt = 5;
        ((StepObject)doc.Objects[5]).ContinueAt = 20;
        Assert.Equal([1, 2, 3, 5, 6, 20], StepNumbering.Assign(doc).Values);
    }

    [Fact]
    public void WeiterMit_WirdGespeichert_OhneWertFehltDasFeld()
    {
        var doc = Doc(start: 1, "s1", "s2");
        Assert.DoesNotContain("continueAt", AnnotationJson.Serialize(doc));
        ((StepObject)doc.Objects[1]).ContinueAt = 5;

        var json = AnnotationJson.Serialize(doc);
        Assert.Contains("\"continueAt\": 5", json);
        Assert.Equal([1, 5], StepNumbering.Assign(AnnotationJson.Deserialize(json)).Values);
    }

    [Fact]
    public void AndereObjekteZählenNichtMit()
    {
        var doc = Doc(start: 1, "s1", "s2");
        doc.Objects.Insert(1, new ArrowObject { Id = "a1", From = new Point(0, 0), To = new Point(1, 1) });
        var n = StepNumbering.Assign(doc);
        Assert.Equal(2, n.Count);
        Assert.Equal(1, n["s1"]);
        Assert.Equal(2, n["s2"]);
    }
}
