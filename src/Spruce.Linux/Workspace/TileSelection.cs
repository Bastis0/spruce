namespace Spruce.Linux.Workspace;

/// <summary>
/// Selecting tiles by mouse and keyboard, as the Windows list does in extended mode. The only state is
/// <see cref="CaptureViewModel.IsSelected"/> itself, so what looks marked is what the commands act on.
/// </summary>
public sealed class TileSelection(Func<IReadOnlyList<CaptureViewModel>> items)
{
    private CaptureViewModel? anchor;
    private CaptureViewModel? cursor;
    private CaptureViewModel? collapseOnRelease;

    /// <summary>Where the keyboard is, or -1.</summary>
    public int CursorIndex => IndexOf(cursor);

    /// <summary>The last position of the cursor: where the keyboard goes on when its tile was deleted.</summary>
    public int Place { get; private set; }

    public void Press(CaptureViewModel item, bool ctrl, bool shift)
    {
        collapseOnRelease = null;
        SetCursor(item);
        if (shift)
        {
            SelectRange(item, keep: ctrl);
            return;
        }
        anchor = item;
        if (ctrl) item.IsSelected = !item.IsSelected;
        // pressing a marked tile of several must not drop the others: they may be about to be dragged together
        else if (item.IsSelected && items().Count(i => i.IsSelected) > 1) collapseOnRelease = item;
        else SelectOnly(item);
    }

    public void DragStarted() => collapseOnRelease = null;

    public void Release()
    {
        if (collapseOnRelease is { } keep) SelectOnly(keep);
        collapseOnRelease = null;
    }

    public void RightPress(CaptureViewModel item)
    {
        SetCursor(item);
        if (item.IsSelected) return;
        anchor = item;
        SelectOnly(item);
    }

    /// <summary>Keyboard: go to a position (clamped), with shift from the anchor. Returns the tile now under the cursor.</summary>
    public CaptureViewModel? MoveTo(int index, bool shift)
    {
        var list = items();
        if (list.Count == 0) return null;
        var item = list[Math.Clamp(index, 0, list.Count - 1)];
        SetCursor(item);
        if (shift) SelectRange(item, keep: false);
        else
        {
            anchor = item;
            SelectOnly(item);
        }
        return item;
    }

    public void SelectAll()
    {
        foreach (var item in items()) item.IsSelected = true;
    }

    private void SetCursor(CaptureViewModel item)
    {
        cursor = item;
        Place = Math.Max(0, IndexOf(item));
    }

    private int IndexOf(CaptureViewModel? item)
    {
        var list = items();
        for (var i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], item)) return i;
        return -1;
    }

    private void SelectRange(CaptureViewModel to, bool keep)
    {
        var from = IndexOf(anchor);
        var end = IndexOf(to);
        if (from < 0)
        {
            anchor = to;
            from = end;
        }
        var list = items();
        for (var i = 0; i < list.Count; i++)
        {
            var inside = i >= Math.Min(from, end) && i <= Math.Max(from, end);
            if (inside) list[i].IsSelected = true;
            else if (!keep) list[i].IsSelected = false;
        }
    }

    private void SelectOnly(CaptureViewModel item)
    {
        foreach (var other in items()) other.IsSelected = ReferenceEquals(other, item);
    }
}
