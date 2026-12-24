namespace Spruce.Core.Geometry;

/// <summary>Rectangle in screen space (integer pixels, may be negative on multi-monitor setups).</summary>
public readonly record struct PixelRect(int X, int Y, int W, int H);
