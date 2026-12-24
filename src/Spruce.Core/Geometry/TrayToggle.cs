namespace Spruce.Core.Geometry;

/// <summary>
/// What a left click on the tray icon does with the collection window: open it, or — when it was just in front —
/// close it again. A click on the tray always takes the focus away from the window before the click arrives, so the
/// window counts as "in front" when it was active a moment ago. A window hidden behind others comes forward instead.
/// </summary>
public static class TrayToggle
{
    public enum Action { Open, Close, Ignore }

    /// <summary>How recently the window may have lost the focus and still count as "in front" at the click.</summary>
    public static readonly TimeSpan FrontWindow = TimeSpan.FromMilliseconds(600);

    /// <param name="openedByClick">When the last click opened the window; the second half of a double click
    /// (within <paramref name="doubleClickTime"/>) is ignored, so a habitual double click does not open and close at once.</param>
    public static Action Decide(bool isOpen, bool isMinimized, bool isActive, DateTime? lastDeactivated, DateTime now,
        DateTime? openedByClick = null, TimeSpan doubleClickTime = default)
    {
        if (openedByClick is { } opened && now - opened >= TimeSpan.Zero && now - opened <= doubleClickTime) return Action.Ignore;
        if (!isOpen || isMinimized) return Action.Open;
        if (isActive) return Action.Close;
        return lastDeactivated is { } t && now - t >= TimeSpan.Zero && now - t <= FrontWindow ? Action.Close : Action.Open;
    }
}
