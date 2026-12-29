using System.Text.Json.Serialization;
using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

[Capabilities(ObjectCapability.Color | ObjectCapability.Shadow | ObjectCapability.Opacity | ObjectCapability.StepSize)]
public sealed class StepObject : AnnotationObject
{
    /// <summary>Limits of <see cref="Size"/> (diameter in image pixels) for the slider and the grips.</summary>
    public const double MinSize = 16, MaxSize = 96;

    public Point At { get; set; }
    public double Size { get; set; } = 32;
    public string Fill { get; set; } = DefaultColor;
    public string TextColor { get; set; } = "#FFFFFF";

    /// <summary>
    /// The count continues with this number from this step on (1, 2, 3, then 5, 6 …); null: one more than the step before.
    /// A jump in the sequence, not the step's stored number - see <see cref="StepNumbering"/> and <see cref="StepOrder"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ContinueAt { get; set; }

    public override void Translate(double dx, double dy) =>
        At = new Point(At.X + dx, At.Y + dy);
}
