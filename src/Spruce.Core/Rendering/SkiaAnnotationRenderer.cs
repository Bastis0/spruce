using SkiaSharp;
using Spruce.Core.Annotations;
using Spruce.Core.Rendering.Painters;

namespace Spruce.Core.Rendering;

public sealed class SkiaAnnotationRenderer : IAnnotationRenderer
{
    /// <summary>The one painter registry: new tool = new painter class + one entry here.</summary>
    static IEnumerable<IObjectPainter> DefaultPainters() =>
    [
        new ArrowPainter(),
        new LinePainter(),
        new RectPainter(),
        new EllipsePainter(),
        new FreehandPainter(),
        new StepPainter(),
        new TextPainter(),
        new CalloutPainter(),
        new HighlightPainter(),
        new ObfuscatePainter(),
        new RedactPainter(),
        new MagnifierPainter(),
    ];

    readonly Dictionary<Type, IObjectPainter> _painters;

    public SkiaAnnotationRenderer() : this(DefaultPainters()) { }

    public SkiaAnnotationRenderer(IEnumerable<IObjectPainter> painters) =>
        _painters = painters.ToDictionary(p => p.Handles);

    /// <summary>
    /// Returns the cropped source with all objects drawn on top. Coordinate convention: annotation objects are stored in
    /// CROPPED-image space (<see cref="CropOperation"/> shifts them when cropping), so they are painted at their stored
    /// coordinates onto the cropped canvas with no extra translation.
    /// </summary>
    public SKBitmap Render(SKBitmap source, AnnotationDocument doc)
    {
        var area = CropArea(source, doc.Crop);
        var output = new SKBitmap(new SKImageInfo(area.Width, area.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(output);
        using var cropped = new SKBitmap();
        if (!source.ExtractSubset(cropped, area))
            throw new InvalidOperationException("The crop area could not be extracted from the source bitmap.");
        using (var image = SKImage.FromBitmap(cropped))
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions());

        var ctx = new RenderContext { Source = cropped, StepNumbers = StepNumbering.Assign(doc) };
        foreach (var obj in doc.Objects)
        {
            if (!_painters.TryGetValue(obj.GetType(), out var painter))
                throw new InvalidOperationException($"No painter is registered for {obj.GetType().Name}.");
            painter.Paint(canvas, obj, ctx);
        }
        return output;
    }

    /// <summary>A crop with zero or negative width or height means "not cropped"; the area is clamped to the source.</summary>
    static SKRectI CropArea(SKBitmap source, CropRect crop)
    {
        if (crop.W <= 0 || crop.H <= 0)
            return new SKRectI(0, 0, source.Width, source.Height);
        var x = Math.Clamp(crop.X, 0, source.Width - 1);
        var y = Math.Clamp(crop.Y, 0, source.Height - 1);
        var r = Math.Min(x + Math.Max(crop.W, 1), source.Width);
        var b = Math.Min(y + Math.Max(crop.H, 1), source.Height);
        return new SKRectI(x, y, r, b);
    }
}
