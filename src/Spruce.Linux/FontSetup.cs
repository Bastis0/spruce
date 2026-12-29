using SkiaSharp;
using Spruce.Core.Rendering;

namespace Spruce.Linux;

/// <summary>
/// The editor's fonts are those of Windows. Where one is missing, a face with the same measures takes its place: for
/// Segoe UI the embedded Selawik (SIL OFL), for the others what the system has, else Selawik too.
/// </summary>
public static class FontSetup
{
    private const string Selawik = "Selawik";

    private static readonly (string Family, string[] Substitutes)[] Wanted =
    [
        ("Segoe UI", []),
        ("Arial", ["Liberation Sans", "Arimo"]),
        ("Calibri", ["Carlito"]),
        ("Consolas", ["Liberation Mono", "Cousine", "DejaVu Sans Mono"]),
    ];

    private static Dictionary<string, string>? uiFamilies;

    public static void Install()
    {
        if (uiFamilies is not null) return;
        var families = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var stream = typeof(FontSetup).Assembly.GetManifestResourceStream("selawk.ttf")!;
        var selawik = SKTypeface.FromStream(stream);
        foreach (var (family, substitutes) in Wanted)
        {
            var face = Installed(family) ?? substitutes.Select(Installed).FirstOrDefault(f => f is not null) ?? selawik;
            TextFonts.Substitute(family, face);
            families[family] = ReferenceEquals(face, selawik) ? "avares://spruce/Assets/Fonts#" + Selawik : face.FamilyName;
        }
        uiFamilies = families;
    }

    /// <summary>The family name for a text box, matching the face the picture is drawn with.</summary>
    public static string UiFamily(string family) => uiFamilies?.GetValueOrDefault(family) ?? family;

    /// <summary>fontconfig answers every name with something: only the font itself counts.</summary>
    private static SKTypeface? Installed(string family)
    {
        var face = SKTypeface.FromFamilyName(family);
        return string.Equals(face?.FamilyName, family, StringComparison.OrdinalIgnoreCase) ? face : null;
    }
}
