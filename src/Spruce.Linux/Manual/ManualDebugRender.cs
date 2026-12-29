#if DEBUG
using Avalonia;
using Avalonia.Media.Imaging;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Manual;

/// <summary><c>--debug-render-manual out.png [chapter]</c>.</summary>
internal static class ManualDebugRender
{
    private const int Width = 900;
    private const int Height = 640;

    public static void Run(string output, int chapter = 0)
    {
        var window = new ManualWindow();
        window.ShowChapter(chapter);
        var content = EditorDebugRender.Layout(window, Width, Height);
        using var target = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
        target.Render(content);
        target.Save(output, new PngBitmapEncoderOptions());
    }
}
#endif
