using System.Collections;
using Spruce.Core.Annotations;
using Spruce.Core.Editing;
using Spruce.Core.Geometry;

namespace Spruce.Core.Tests.Editing;

/// <summary>
/// Every concrete annotation type must be clickable and changeable in the editor: a new type that HitTesting or
/// ObjectResize forgot would otherwise be drawn but could never be selected (nothing else enforces it).
/// </summary>
public class ObjectEditabilityTests
{
    /// <summary>Types that can only be moved (and rotated), not resized by a grip.</summary>
    private static readonly HashSet<Type> MoveOnly = [typeof(StepObject), typeof(FreehandObject)];

    private static IEnumerable<Type> ConcreteTypes() =>
        typeof(AnnotationObject).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(AnnotationObject)) && !t.IsAbstract);

    /// <summary>
    /// A new instance with real geometry: every Rect property becomes a box, every Point property a distinct point, every
    /// point list three corners. Generic on purpose, so a new type needs no entry here.
    /// </summary>
    private static AnnotationObject Build(Type type)
    {
        var obj = (AnnotationObject)Activator.CreateInstance(type)!;
        var next = 0;
        foreach (var property in type.GetProperties().Where(p => p.CanWrite || p.PropertyType.IsAssignableTo(typeof(IList))))
        {
            if (property.PropertyType == typeof(Rect)) property.SetValue(obj, new Rect(40 + 150 * next++, 40, 100, 60));
            else if (property.PropertyType == typeof(Point)) property.SetValue(obj, new Point(60 + 70 * next++, 70 + 30 * next));
            else if (property.GetValue(obj) is List<Point> points) points.AddRange([new Point(20, 20), new Point(120, 30), new Point(70, 110)]);
        }
        return obj;
    }

    [Fact]
    public void TypErkennungFindetDieObjekttypen()
    {
        // an empty or tiny list would make the test below pass without checking anything
        var types = ConcreteTypes().ToList();
        Assert.NotEmpty(types);
        Assert.True(types.Count >= 12, $"nur {types.Count} Objekttypen gefunden: {string.Join(", ", types.Select(t => t.Name))}");
    }

    [Fact]
    public void JederObjekttypIstAnklickbarUndAenderbar()
    {
        var problems = new List<string>();
        Assert.True(ConcreteTypes().Count() >= 12, "Typ-Erkennung liefert zu wenige Objekttypen");
        foreach (var type in ConcreteTypes())
        {
            var obj = Build(type);

            if (HitTesting.FrameOf(obj) == default) problems.Add($"{type.Name}: HitTesting.FrameOf kennt den Typ nicht");

            var grips = HitTesting.HandlesOf(obj).Where(h => h.Handle != Handle.Rotate).ToList();
            if (grips.Count == 0 && !MoveOnly.Contains(type)) problems.Add($"{type.Name}: HitTesting.HandlesOf liefert keine Griffe (oder als nur verschiebbar eintragen)");

            var frame = HitTesting.FrameOf(obj); // its corner is a stroke point of a freehand line
            var probes = grips.Select(g => g.Position).Append(HitTesting.CenterOf(obj)).Append(new Point(frame.X, frame.Y));
            if (!probes.Any(p => HitTesting.Hits(obj, p, 3))) problems.Add($"{type.Name}: HitTesting.Hits trifft das Objekt nicht");

            var before = AnnotationJson.Serialize(TestHelpers.Doc(obj));
            if (grips.Count > 0)
            {
                var (handle, at) = grips[0];
                ObjectResize.Apply(obj, handle, new Point(at.X - 17, at.Y - 13));
            }
            else
            {
                obj.Translate(5, 5);
            }
            if (AnnotationJson.Serialize(TestHelpers.Doc(obj)) == before)
                problems.Add($"{type.Name}: {(grips.Count > 0 ? "ObjectResize.Apply" : "Translate")} ändert nichts");
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }
}
