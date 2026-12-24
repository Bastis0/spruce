using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.Fill | ObjectCapability.FontFamily | ObjectCapability.FontSize | ObjectCapability.Border)]
public sealed class TextObject : AnnotationObject
{
    public Rect Bounds { get; set; }
    public string Text { get; set; } = "";
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 18;
    public string? Background { get; set; }
    public string? BorderColor { get; set; }

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
