using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering;

public interface IAnnotationRenderer
{
    /// <summary>Returns a new bitmap: the cropped source with all annotation objects drawn on top (objects are in cropped-image space).</summary>
    SKBitmap Render(SKBitmap source, AnnotationDocument doc);
}

/// <summary>Draws one kind of annotation object. Register new painters in <see cref="SkiaAnnotationRenderer"/>.</summary>
public interface IObjectPainter
{
    Type Handles { get; }
    void Paint(SKCanvas canvas, AnnotationObject obj, RenderContext ctx);
}

public sealed class RenderContext
{
    /// <summary>
    /// The CROPPED source bitmap, never the canvas being drawn on. Object coordinates are in cropped-image space,
    /// so a pixel at (x, y) here is the pixel under an object coordinate (x, y). Region painters (obfuscate, magnifier) read from it.
    /// </summary>
    public required SKBitmap Source { get; init; }
    public required IReadOnlyDictionary<string, int> StepNumbers { get; init; }
}
