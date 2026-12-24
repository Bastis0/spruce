using SkiaSharp;
using Spruce.Core.Annotations;

namespace Spruce.Core.Rendering.Painters;

/// <summary>
/// Shared frame of all painters: opacity and shadow apply to the whole object at once (via a layer, so overlapping
/// parts do not double-blend) and rotation is around the object center.
/// </summary>
public abstract class FramedPainter<T> : IObjectPainter where T : AnnotationObject
{
    public Type Handles => typeof(T);

    public void Paint(SKCanvas canvas, AnnotationObject obj, RenderContext ctx)
    {
        var o = (T)obj;
        var opacity = Math.Clamp(o.Opacity, 0, 1);
        var restore = canvas.Save();
        if (UsesLayer && (opacity < 1 || o.Shadow))
        {
            using var layer = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(opacity * 255)) };
            if (o.Shadow)
                layer.ImageFilter = SKImageFilter.CreateDropShadow(3, 3, 3, 3, SKColors.Black.WithAlpha(0x80));
            canvas.SaveLayer(layer);
        }
        if (Rotates && o.RotationDegrees != 0)
        {
            var c = Center(o);
            canvas.RotateDegrees((float)o.RotationDegrees, c.X, c.Y);
        }
        Draw(canvas, o, ctx);
        canvas.RestoreToCount(restore);
    }

    /// <summary>False when the painter handles opacity itself (blend modes do not work inside a layer).</summary>
    protected virtual bool UsesLayer => true;

    /// <summary>False for painters that read the source image, where rotating the canvas would rotate the read pixels.</summary>
    protected virtual bool Rotates => true;

    protected abstract SKPoint Center(T o);
    protected abstract void Draw(SKCanvas canvas, T o, RenderContext ctx);
}

static class ObjectFrame
{
    public static SKRect ToSk(Geometry.Rect r) => new((float)r.X, (float)r.Y, (float)(r.X + r.W), (float)(r.Y + r.H));
}
