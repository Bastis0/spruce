using System.Globalization;
using Spruce.Core.Annotations;

namespace Spruce.Core.Editing;

/// <summary>
/// Which editable properties an object type shows (declared on the class, see <see cref="CapabilitiesAttribute"/>), and how the abstract
/// "colour" and "fill" map onto the concrete fields. Shared by the property bar and the tool defaults.
/// </summary>
public static class ObjectProperties
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, ObjectCapability> Cache = new();

    /// <summary>What the object type declares with <see cref="CapabilitiesAttribute"/>; nothing when it declares nothing.</summary>
    public static ObjectCapability CapabilitiesOf(AnnotationObject o) =>
        Cache.GetOrAdd(o.GetType(), t => ((CapabilitiesAttribute?)Attribute.GetCustomAttribute(t, typeof(CapabilitiesAttribute), false))?.Capabilities ?? ObjectCapability.None);

    private static bool Has(AnnotationObject o, ObjectCapability c) => (CapabilitiesOf(o) & c) != 0;

    public static bool SupportsColor(AnnotationObject o) => Has(o, ObjectCapability.Color);
    public static bool SupportsWidth(AnnotationObject o) => Has(o, ObjectCapability.Width);
    public static bool SupportsDash(AnnotationObject o) => Has(o, ObjectCapability.Dash);
    public static bool SupportsShadow(AnnotationObject o) => Has(o, ObjectCapability.Shadow);
    public static bool SupportsOpacity(AnnotationObject o) => Has(o, ObjectCapability.Opacity);
    public static bool SupportsFill(AnnotationObject o) => Has(o, ObjectCapability.Fill);
    public static bool SupportsHeads(AnnotationObject o) => Has(o, ObjectCapability.Heads);
    public static bool SupportsCurved(AnnotationObject o) => Has(o, ObjectCapability.Curved);
    public static bool SupportsCornerRadius(AnnotationObject o) => Has(o, ObjectCapability.CornerRadius);
    public static bool SupportsFontFamily(AnnotationObject o) => Has(o, ObjectCapability.FontFamily);
    public static bool SupportsFontSize(AnnotationObject o) => Has(o, ObjectCapability.FontSize);
    public static bool SupportsStepSize(AnnotationObject o) => Has(o, ObjectCapability.StepSize);
    public static bool SupportsObfuscate(AnnotationObject o) => Has(o, ObjectCapability.Obfuscate);
    public static bool SupportsBorder(AnnotationObject o) => Has(o, ObjectCapability.Border);

    /// <summary>Steps and redactions are coloured through their fill (a step also keeps its number legible), everything else through the stroke colour.</summary>
    public static string GetColor(AnnotationObject o) => o switch
    {
        StepObject s => s.Fill,
        RedactObject r => r.Fill,
        _ => o.Color,
    };

    public static void SetColor(AnnotationObject o, string color)
    {
        switch (o)
        {
            case StepObject s:
                s.Fill = color;
                s.TextColor = ContrastTextColor(color);
                break;
            case RedactObject r: r.Fill = color; break;
            default: o.Color = color; break;
        }
    }

    /// <summary>Fill colour of a shape, a callout or the background of a text; null = no fill.</summary>
    public static string? GetFill(AnnotationObject o) => o switch
    {
        RectObject r => r.Fill,
        EllipseObject e => e.Fill,
        CalloutObject c => c.Fill,
        TextObject t => t.Background,
        _ => null,
    };

    /// <summary>"No fill" (null) is ignored by a callout, whose bubble always has one.</summary>
    public static void SetFill(AnnotationObject o, string? fill)
    {
        switch (o)
        {
            case RectObject r: r.Fill = fill; break;
            case EllipseObject e: e.Fill = fill; break;
            case CalloutObject c when fill is not null: c.Fill = fill; break;
            case TextObject t: t.Background = fill; break;
        }
    }

    /// <summary>Frame colour around a text box; null = no frame ("Rahmen: kein").</summary>
    public static string? GetBorder(AnnotationObject o) => o is TextObject t ? t.BorderColor : null;

    public static void SetBorder(AnnotationObject o, string? color)
    {
        if (o is TextObject t) t.BorderColor = color;
    }

    /// <summary>Black on light, white on dark fills (perceived luminance).</summary>
    public static string ContrastTextColor(string hexColor)
    {
        if (hexColor is not { Length: 7 } || hexColor[0] != '#'
            || !int.TryParse(hexColor.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            return "#FFFFFF";
        double r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
        return 0.299 * r + 0.587 * g + 0.114 * b >= 150 ? "#000000" : "#FFFFFF";
    }
}
