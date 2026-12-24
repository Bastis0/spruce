namespace Spruce.Core.Annotations;

public enum DashStyle { Solid, Dashed, Dotted }

public enum ArrowHead { None, Filled, Open, Line }

/// <summary>
/// Base of everything drawn on top of the image. Coordinates are in image space.
/// Order in <see cref="AnnotationDocument.Objects"/> is the drawing order.
/// </summary>
public abstract class AnnotationObject
{
    public const string DefaultColor = "#1F5C3A";

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Color { get; set; } = DefaultColor;
    public double Width { get; set; } = 4;
    public DashStyle Dash { get; set; } = DashStyle.Solid;
    public bool Shadow { get; set; }
    public double Opacity { get; set; } = 1;
    public double RotationDegrees { get; set; }

    /// <summary>Moves every coordinate of the object by the given offset.</summary>
    public abstract void Translate(double dx, double dy);
}
