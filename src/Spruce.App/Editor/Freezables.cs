using System.Windows;
using System.Windows.Media;

namespace Spruce.App.Editor;

/// <summary>The one place that freezes brushes and pens for the editor's static drawing resources.</summary>
internal static class Freezables
{
    public static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    public static Pen FrozenPen(Brush brush, double thickness) => Frozen(new Pen(brush, thickness));
}
