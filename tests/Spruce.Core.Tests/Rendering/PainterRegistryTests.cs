using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Rendering;
using static Spruce.Core.Tests.TestHelpers;

namespace Spruce.Core.Tests.Rendering;

public class PainterRegistryTests
{
    [Fact]
    public void JederKonkreteObjekttypHatEinenMaler()
    {
        var types = typeof(AnnotationObject).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(AnnotationObject)) && !t.IsAbstract).ToList();
        Assert.NotEmpty(types);
        var renderer = new SkiaAnnotationRenderer();
        var missing = new List<string>();
        foreach (var type in types)
        {
            var obj = (AnnotationObject)Activator.CreateInstance(type)!;
            try { renderer.Render(White(40, 40), Doc(obj)).Dispose(); }
            catch (InvalidOperationException e) when (e.Message.Contains("No painter")) { missing.Add(type.Name); }
        }
        Assert.True(missing.Count == 0, "Objekttypen ohne Maler: " + string.Join(", ", missing));
    }
}
