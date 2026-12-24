using Spruce.Core.Geometry;

namespace Spruce.App.Capture;

/// <summary>The user's choice, in pixels of the virtual-screen bitmap (not screen coordinates).</summary>
public sealed record CaptureResult(PixelRect BitmapRect);
