using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.StepSize)]
public sealed class StepObject : AnnotationObject
{
    public Point At { get; set; }
    public double Size { get; set; } = 32;
    public string Fill { get; set; } = DefaultColor;
    public string TextColor { get; set; } = "#FFFFFF";

    public override void Translate(double dx, double dy) =>
        At = new Point(At.X + dx, At.Y + dy);
}
