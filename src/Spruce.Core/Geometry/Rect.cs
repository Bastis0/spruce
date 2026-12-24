namespace Spruce.Core.Geometry;

/// <summary>Rectangle in image space (floating point, origin top-left of the image).</summary>
public readonly record struct Rect(double X, double Y, double W, double H);
