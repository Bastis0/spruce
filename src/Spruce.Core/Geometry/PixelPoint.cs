namespace Spruce.Core.Geometry;

/// <summary>Point in screen space (integer pixels, may be negative on multi-monitor setups).</summary>
public readonly record struct PixelPoint(int X, int Y);
