using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>A display in physical screen pixels; <paramref name="Dpi"/> is the effective DPI (96 = 100 %).</summary>
public sealed record MonitorInfo(PixelRect Bounds, bool IsPrimary, uint Dpi);
