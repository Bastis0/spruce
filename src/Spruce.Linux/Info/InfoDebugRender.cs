#if DEBUG
using Avalonia;
using Avalonia.Media.Imaging;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Info;

/// <summary><c>--debug-render-info out.png</c>.</summary>
internal static class InfoDebugRender
{
    private const int Width = 460;
    private const int Height = 480;

    public static void Run(string output)
    {
        var content = EditorDebugRender.Layout(new InfoWindow(), Width, Height);
        using var target = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
        target.Render(content);
        target.Save(output, new PngBitmapEncoderOptions());
    }
}
#endif
