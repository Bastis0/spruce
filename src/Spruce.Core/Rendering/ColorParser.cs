using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering;

public static class ColorParser
{
    /// <summary>Parses "#RRGGBB" (or "#AARRGGBB"); falls back to the accent color on bad input.</summary>
    public static SKColor Parse(string? value) =>
        value is not null && SKColor.TryParse(value, out var c) ? c : SKColor.Parse(AnnotationObject.DefaultColor);
}
