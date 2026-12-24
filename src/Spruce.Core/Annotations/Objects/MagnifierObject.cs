using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Width | ObjectCapability.Shadow | ObjectCapability.Opacity)]
public sealed class MagnifierObject : AnnotationObject
{
    public Rect SourceBounds { get; set; }
    public Rect TargetBounds { get; set; }
    public double Zoom { get; set; } = 2;

    public override void Translate(double dx, double dy)
    {
        SourceBounds = SourceBounds with { X = SourceBounds.X + dx, Y = SourceBounds.Y + dy };
        TargetBounds = TargetBounds with { X = TargetBounds.X + dx, Y = TargetBounds.Y + dy };
    }
}
