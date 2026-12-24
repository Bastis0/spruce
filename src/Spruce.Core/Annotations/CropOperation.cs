namespace Spruce.Core.Annotations;

public static class CropOperation
{
    /// <summary>
    /// Crops the document. <paramref name="newCropInCurrentCoordinates"/> is relative to the
    /// current (already cropped) image. All objects move by the negated new origin and
    /// <see cref="AnnotationDocument.Crop"/> becomes the rectangle in original-image coordinates.
    /// Objects that end up outside the new image are kept: the crop is non-destructive, <see cref="Reset"/> brings them back.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The new crop is smaller than one pixel in width or height; nothing is changed.</exception>
    public static void Apply(AnnotationDocument doc, CropRect newCropInCurrentCoordinates)
    {
        if (newCropInCurrentCoordinates.W < 1 || newCropInCurrentCoordinates.H < 1)
            throw new ArgumentOutOfRangeException(nameof(newCropInCurrentCoordinates), newCropInCurrentCoordinates, "A crop must be at least 1 x 1 pixel.");

        var combined = Combine(doc.Crop, newCropInCurrentCoordinates);
        foreach (var o in doc.Objects)
            o.Translate(-newCropInCurrentCoordinates.X, -newCropInCurrentCoordinates.Y);
        doc.Crop = combined;
    }

    /// <summary>
    /// Undoes all crops: the full original image is shown again and every object moves back by the current crop origin,
    /// so it sits at its original position. A document that is not cropped is left unchanged.
    /// </summary>
    public static void Reset(AnnotationDocument doc, (int Width, int Height) originalSize)
    {
        if (doc.Crop.W == 0 || doc.Crop.H == 0) return;
        foreach (var o in doc.Objects)
            o.Translate(doc.Crop.X, doc.Crop.Y);
        doc.Crop = new CropRect(0, 0, originalSize.Width, originalSize.Height);
    }

    /// <summary>
    /// Returns <paramref name="newCrop"/> (relative to the current image) in original-image coordinates.
    /// An existing crop with zero width or height means "not cropped yet": its origin counts as (0,0).
    /// </summary>
    public static CropRect Combine(CropRect existing, CropRect newCrop)
    {
        if (existing.W == 0 || existing.H == 0)
            return newCrop;
        return new CropRect(existing.X + newCrop.X, existing.Y + newCrop.Y, newCrop.W, newCrop.H);
    }
}
