using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

public enum ObfuscateMode { Pixelate, Blur }

[Capabilities(ObjectCapability.Obfuscate)]
public sealed class ObfuscateObject : AnnotationObject
{
    public Rect Bounds { get; set; }
    public ObfuscateMode Mode { get; set; } = ObfuscateMode.Pixelate;
    public double Strength { get; set; } = 12;

    public override void Translate(double dx, double dy) =>
        Bounds = Bounds with { X = Bounds.X + dx, Y = Bounds.Y + dy };
}
