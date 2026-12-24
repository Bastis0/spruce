using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Dash | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.Heads | ObjectCapability.Curved)]
public sealed class ArrowObject : AnnotationObject
{
    public Point From { get; set; }
    public Point To { get; set; }
    public ArrowHead StartHead { get; set; } = ArrowHead.None;
    public ArrowHead EndHead { get; set; } = ArrowHead.Filled;
    public bool Curved { get; set; }

    public override void Translate(double dx, double dy)
    {
        From = new Point(From.X + dx, From.Y + dy);
        To = new Point(To.X + dx, To.Y + dy);
    }
}
