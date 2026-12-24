using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Dash | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.Fill | ObjectCapability.CornerRadius)]
public sealed class RectObject : AnnotationObject
{
    public Rect Bounds { get; set; }
    public string? Fill { get; set; }
    public double CornerRadius { get; set; }

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
