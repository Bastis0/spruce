using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Dash | ObjectCapability.Shadow | ObjectCapability.Opacity)]
public sealed class FreehandObject : AnnotationObject
{
    public List<Point> Points { get; init; } = new();
    public bool Closed { get; set; }

    public override void Translate(double dx, double dy)
    {
        for (var i = 0; i < Points.Count; i++)
            Points[i] = new Point(Points[i].X + dx, Points[i].Y + dy);
    }
}
