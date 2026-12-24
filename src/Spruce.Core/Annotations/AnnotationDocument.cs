using System.Text.Json.Serialization;
using Spruce.Core.Geometry;

namespace Spruce.Core.Annotations;

public sealed class AnnotationDocument
{
    public int Format { get; init; } = 1;
    public string Source { get; set; } = "";
    public CropRect Crop { get; set; }
    public int NumberingStart { get; set; } = 1;

    [JsonPropertyName("imageEffects")]
    public ImageEffects Effects { get; init; } = new();

    public List<AnnotationObject> Objects { get; init; } = new();
}

/// <summary>Crop area in source-image pixels.</summary>
public readonly record struct CropRect(int X, int Y, int W, int H)
{
    public Rect ToRect() => new(X, Y, W, H);
}

public enum BorderStyle { None, Simple, Shadowed, Torn }

public enum WatermarkPosition { TopLeft, TopRight, BottomLeft, BottomRight, Center }

public sealed class WatermarkSettings
{
    public string Text { get; set; } = "";
    public string Color { get; set; } = "#FFFFFF";
    public double Opacity { get; set; } = 0.5;
    public WatermarkPosition Position { get; set; } = WatermarkPosition.BottomRight;
    public int FontSize { get; set; } = 24;
}

/// <summary>Image effects data only; drawing them is not part of the model.</summary>
public sealed class ImageEffects
{
    public BorderStyle Border { get; set; } = BorderStyle.None;
    public string BorderColor { get; set; } = "#000000";
    public int BorderWidth { get; set; } = 1;
    public bool Shadow { get; set; }
    public int CornerRadius { get; set; }
    public bool TornEdges { get; set; }
    public bool Reflection { get; set; }
    public int Margin { get; set; }
    public string MarginColor { get; set; } = "#FFFFFF";
    public WatermarkSettings? Watermark { get; set; }
    public int RotateDegrees { get; set; }
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }
    public int? ResizeWidth { get; set; }

    /// <summary>True when no effect is switched on.</summary>
    [JsonIgnore]
    public bool IsDefault => Matches(new ImageEffects());

    /// <summary>Switches every effect off again (on this very object, so the document keeps its reference).</summary>
    public void Reset()
    {
        var d = new ImageEffects();
        Border = d.Border;
        BorderColor = d.BorderColor;
        BorderWidth = d.BorderWidth;
        Shadow = d.Shadow;
        CornerRadius = d.CornerRadius;
        TornEdges = d.TornEdges;
        Reflection = d.Reflection;
        Margin = d.Margin;
        MarginColor = d.MarginColor;
        Watermark = d.Watermark;
        RotateDegrees = d.RotateDegrees;
        FlipHorizontal = d.FlipHorizontal;
        FlipVertical = d.FlipVertical;
        ResizeWidth = d.ResizeWidth;
    }

    private bool Matches(ImageEffects d) =>
        Border == d.Border && BorderColor == d.BorderColor && BorderWidth == d.BorderWidth && Shadow == d.Shadow
        && CornerRadius == d.CornerRadius && TornEdges == d.TornEdges && Reflection == d.Reflection && Margin == d.Margin
        && MarginColor == d.MarginColor && Watermark is null && RotateDegrees == d.RotateDegrees
        && FlipHorizontal == d.FlipHorizontal && FlipVertical == d.FlipVertical && ResizeWidth is null;
}

/// <summary>Thrown for a document with an unknown format number or object type.</summary>
public sealed class UnsupportedFormatException : Exception
{
    public UnsupportedFormatException(string message) : base(message) { }
    public UnsupportedFormatException(string message, Exception inner) : base(message, inner) { }
}
