using SkiaSharp;
using Spruce.Core.Rendering.Painters;

namespace Spruce.Core.Rendering;

/// <summary>
/// Which face a font name is drawn with. A system without the font named in a document may put another one in its place;
/// the document keeps the name.
/// </summary>
public static class TextFonts
{
    public static void Substitute(string family, SKTypeface typeface) => TextLayout.Substitute(family, typeface);

    public static SKTypeface Resolve(string family) => TextLayout.Resolve(family);
}
