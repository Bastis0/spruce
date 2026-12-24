using System;
using System.Windows.Input;
using Spruce.Core.Geometry;

namespace Spruce.App.Editor;

/// <summary>
/// The keyboard modifiers the drawing aids look at (Shift: 15 degree steps, Ctrl: horizontal/vertical lock, Alt: no grid
/// snapping). One place to ask, and one seam for tests: <c>Keyboard.Modifiers</c> cannot be set in a test, so a test fakes
/// the state for its own thread with <see cref="Fake"/>.
/// </summary>
internal static class EditorInput
{
    [ThreadStatic]
    private static ModifierKeys? faked;

    /// <summary>The modifiers held right now (or the faked ones, in a test).</summary>
    public static ModifierKeys Modifiers => faked ?? Keyboard.Modifiers;

    public static bool AltHeld => (Modifiers & ModifierKeys.Alt) != 0;

    /// <summary>Ctrl wins over Shift: see <see cref="DragGeometry.Constraint"/>.</summary>
    public static LineConstraint LineConstraint =>
        DragGeometry.Constraint((Modifiers & ModifierKeys.Shift) != 0, (Modifiers & ModifierKeys.Control) != 0);

    /// <summary>For tests: pretends these modifiers are held on the calling thread until the result is disposed.</summary>
    public static IDisposable Fake(ModifierKeys modifiers)
    {
        var before = faked;
        faked = modifiers;
        return new Restore(before);
    }

    private sealed class Restore(ModifierKeys? before) : IDisposable
    {
        public void Dispose() => faked = before;
    }
}
