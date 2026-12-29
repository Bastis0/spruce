using Avalonia.Input;
using System;
using Spruce.Core.Geometry;

namespace Spruce.Linux.Editor;

/// <summary>
/// The keyboard modifiers the drawing aids look at (Shift: 15 degree steps, Ctrl: horizontal/vertical lock, Alt: no grid
/// snapping). Avalonia has no global keyboard state, so canvas and window keep <see cref="Current"/> up to date from their
/// input events (and clear it when the window loses the focus); a test fakes the state for its own thread with <see cref="Fake"/>.
/// </summary>
internal static class EditorInput
{
    [ThreadStatic]
    private static KeyModifiers? faked;

    /// <summary>The modifiers held right now (or the faked ones, in a test).</summary>
    public static KeyModifiers Modifiers => faked ?? Current;

    /// <summary>The modifiers of the latest keyboard or mouse event.</summary>
    public static KeyModifiers Current { get; set; }

    public static bool AltHeld => (Modifiers & KeyModifiers.Alt) != 0;

    /// <summary>Ctrl wins over Shift: see <see cref="DragGeometry.Constraint"/>.</summary>
    public static LineConstraint LineConstraint =>
        DragGeometry.Constraint((Modifiers & KeyModifiers.Shift) != 0, (Modifiers & KeyModifiers.Control) != 0);

    /// <summary>For tests: pretends these modifiers are held on the calling thread until the result is disposed.</summary>
    public static IDisposable Fake(KeyModifiers modifiers)
    {
        var before = faked;
        faked = modifiers;
        return new Restore(before);
    }

    private sealed class Restore(KeyModifiers? before) : IDisposable
    {
        public void Dispose() => faked = before;
    }
}
