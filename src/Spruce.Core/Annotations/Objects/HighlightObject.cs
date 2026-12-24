using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Opacity)]
public sealed class HighlightObject : AnnotationObject
{
    public HighlightObject()
    {
        Opacity = 0.4;
    }

    public Rect Bounds { get; set; }

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
