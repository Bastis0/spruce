using Spruce.Core.Annotations;
using Spruce.Core.Editing;

namespace Spruce.Core.Tests.Editing;

/// <summary>The last used properties of every tool survive a restart (SpruceData/tool-defaults.json).</summary>
public sealed class ToolDefaultsStoreTests : IDisposable
{
    private readonly string dir = TempDirectory.NewPath("spruce-tooldefaults");
    private string File => Path.Combine(dir, "tool-defaults.json");

    public ToolDefaultsStoreTests() => Directory.CreateDirectory(dir);

    public void Dispose() => TempDirectory.Delete(dir);

    [Fact]
    public void Kasten_AlleEigenschaftenUeberlebenDenNeustart()
    {
        var before = TestDefaults.Create("#1F5C3A", 4);
        before.Edit("rect", o =>
        {
            var r = (RectObject)o;
            r.Color = "#D93025";
            r.Width = 7;
            r.Dash = DashStyle.Dotted;
            r.Shadow = true;
            r.Opacity = 0.8;
            r.Fill = "#FFF3B0";
            r.CornerRadius = 12;
        });
        ToolDefaultsStore.Save(File, before);

        var after = TestDefaults.Create("#1F5C3A", 4);
        ToolDefaultsStore.Load(File, after);

        var rect = Assert.IsType<RectObject>(after.CreateObject("rect"));
        Assert.Equal("#D93025", rect.Color);
        Assert.Equal(7, rect.Width);
        Assert.Equal(DashStyle.Dotted, rect.Dash);
        Assert.True(rect.Shadow);
        Assert.Equal(0.8, rect.Opacity);
        Assert.Equal("#FFF3B0", rect.Fill);
        Assert.Equal(12, rect.CornerRadius);
    }

    [Fact]
    public void JedesWerkzeug_WirdGespeichertUndGeladen()
    {
        var before = TestDefaults.Create("#1F5C3A", 4);
        foreach (var id in before.ToolIds) before.Edit(id, o => o.Opacity = 0.5);
        ToolDefaultsStore.Save(File, before);

        var after = TestDefaults.Create("#1F5C3A", 4);
        var applied = ToolDefaultsStore.Load(File, after);

        Assert.Equal(before.ToolIds.Count(), applied);
        foreach (var id in after.ToolIds) Assert.Equal(0.5, after.CreateObject(id).Opacity);
    }

    [Fact]
    public void Pfeil_SpitzenUndBogenBleiben()
    {
        var before = TestDefaults.Create("#1F5C3A", 4);
        before.Edit("arrow", o => { ((ArrowObject)o).StartHead = ArrowHead.Filled; ((ArrowObject)o).Curved = true; });
        ToolDefaultsStore.Save(File, before);

        var after = TestDefaults.Create("#1F5C3A", 4);
        ToolDefaultsStore.Load(File, after);

        var arrow = Assert.IsType<ArrowObject>(after.CreateObject("arrow"));
        Assert.Equal(ArrowHead.Filled, arrow.StartHead);
        Assert.True(arrow.Curved);
    }

    [Fact]
    public void OhneDatei_BleibenDieStartwerte()
    {
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        Assert.Equal(0, ToolDefaultsStore.Load(File, defaults));
        Assert.Equal("#1F5C3A", defaults.CreateObject("rect").Color);
    }

    [Fact]
    public void KaputteDatei_BleibenDieStartwerte_UndWirftNicht()
    {
        System.IO.File.WriteAllText(File, "{ das ist kein json");
        var defaults = TestDefaults.Create("#1F5C3A", 4);
        Assert.Equal(0, ToolDefaultsStore.Load(File, defaults));
        Assert.Equal("#1F5C3A", defaults.CreateObject("rect").Color);
    }

    [Fact]
    public void UnbekanntesWerkzeugOderFremderTyp_WirdUebersprungen_DerRestGeladen()
    {
        System.IO.File.WriteAllText(File, """
            {
              "format": 1,
              "tools": {
                "zauberstab": { "type": "rect", "id": "x", "color": "#000000" },
                "arrow": { "type": "rect", "id": "y", "color": "#000000" },
                "ellipse": { "type": "ellipse", "id": "z", "color": "#123456", "bounds": [0, 0, 0, 0] },
                "line": { "type": "sparkle" }
              }
            }
            """);
        var defaults = TestDefaults.Create("#1F5C3A", 4);

        Assert.Equal(1, ToolDefaultsStore.Load(File, defaults));
        Assert.Equal("#1F5C3A", defaults.CreateObject("arrow").Color);
        Assert.Equal("#123456", defaults.CreateObject("ellipse").Color);
        Assert.Equal("#1F5C3A", defaults.CreateObject("line").Color);
    }

    [Fact]
    public void Laden_IstKeineAenderung()
    {
        // loading must not trigger the write-back (and must not write the settings colour)
        var before = TestDefaults.Create("#1F5C3A", 4);
        before.Edit("rect", o => o.Color = "#D93025");
        ToolDefaultsStore.Save(File, before);

        var after = TestDefaults.Create("#1F5C3A", 4);
        var events = 0;
        after.Changed += (_, _) => events++;
        ToolDefaultsStore.Load(File, after);

        Assert.Equal(0, events);
    }

    [Fact]
    public void Speichern_SchreibtLesbaresJsonOhneTempReste()
    {
        ToolDefaultsStore.Save(File, TestDefaults.Create("#1F5C3A", 4));

        var text = System.IO.File.ReadAllText(File);
        Assert.Contains("\"rect\"", text);
        Assert.Contains("\n", text);
        Assert.Single(Directory.GetFiles(dir));
    }
}
