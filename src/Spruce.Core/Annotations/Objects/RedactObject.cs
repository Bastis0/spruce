using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color)]
public sealed class RedactObject : AnnotationObject
{
    public Rect Bounds { get; set; }
    public string Fill { get; set; } = "#000000";

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
