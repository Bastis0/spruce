using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.Fill | ObjectCapability.FontSize)]
public sealed class CalloutObject : AnnotationObject
{
    public Rect Bounds { get; set; }
    public string Text { get; set; } = "";
    public Point Tail { get; set; }
    public double FontSize { get; set; } = 18;
    public string Fill { get; set; } = "#FFFFFF";

    public override void Translate(double dx, double dy)
    {
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
        Tail = new Point(Tail.X + dx, Tail.Y + dy);
    }
}
