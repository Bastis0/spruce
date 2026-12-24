namespace Spruce.Core.Geometry;

/// <summary>
/// One window of the capture-time snapshot: its rectangle in screen pixels (children already clipped to their parent) and
/// the index of its parent in <see cref="WindowTree.Nodes"/>, -1 for a top-level window.
/// </summary>
public readonly record struct WindowNode(PixelRect Bounds, int Parent);

/// <summary>
/// Top-level windows and their visible child windows as a flat list with parent links, in Z-order (topmost first among
/// siblings); a parent always comes before its children. Built once when the screen is captured, so hovering in the
/// overlay never asks Windows again.
/// </summary>
public sealed class WindowTree
{
    /// <summary>Upper bound for the number of child rectangles recorded, so a window with thousands of controls cannot slow the capture start.</summary>
    public const int MaxChildren = 2000;

    public static readonly WindowTree Empty = new([]);

    private readonly List<int>[] children;
    private readonly List<int> topLevel = [];

    public WindowTree(IReadOnlyList<WindowNode> nodes)
    {
        Nodes = nodes;
        children = new List<int>[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
        {
            var parent = nodes[i].Parent;
            if (parent < 0) topLevel.Add(i);
            else if (parent < i) (children[parent] ??= []).Add(i); // a link forward or out of range is ignored
        }
    }

    public IReadOnlyList<WindowNode> Nodes { get; }

    /// <summary>
    /// The rectangles under the point from the deepest child window up to its top-level window (the topmost one containing the
    /// point); empty when no window is there. Consecutive equal rectangles (a child filling its parent) appear once.
    /// </summary>
    public IReadOnlyList<PixelRect> ChainAt(PixelPoint p)
    {
        var path = new List<PixelRect>();
        var current = FirstContaining(topLevel, p);
        while (current >= 0)
        {
            if (path.Count == 0 || path[^1] != Nodes[current].Bounds) path.Add(Nodes[current].Bounds);
            current = children[current] is { } kids ? FirstContaining(kids, p) : -1;
        }
        path.Reverse();
        return path;
    }

    private int FirstContaining(List<int> candidates, PixelPoint p)
    {
        foreach (var i in candidates)
            if (Contains(Nodes[i].Bounds, p)) return i;
        return -1;
    }

    private static bool Contains(PixelRect r, PixelPoint p) => p.X >= r.X && p.X < r.X + r.W && p.Y >= r.Y && p.Y < r.Y + r.H;
}

/// <summary>
/// What the capture overlay highlights in window mode: the deepest window rectangle under the pointer; the mouse wheel widens
/// it step by step to the parent, up to the top-level window and then the monitor, and narrows it again. A widened choice
/// stays while the pointer remains inside it, so both "this panel" and "the whole window" are one gesture away.
/// </summary>
public sealed class WindowPicker(WindowTree tree, IReadOnlyList<PixelRect> monitors)
{
    private IReadOnlyList<PixelRect> chain = [];
    private int level;

    /// <summary>The highlighted rectangle in screen pixels; null when nothing (not even a monitor) is under the pointer.</summary>
    public PixelRect? Current => level < chain.Count ? chain[level] : null;

    public void MoveTo(PixelPoint p)
    {
        var previous = level > 0 ? Current : null;
        var next = new List<PixelRect>(tree.ChainAt(p));
        if (PixelRectMath.FirstContaining(monitors, p) is { } monitor && (next.Count == 0 || next[^1] != monitor)) next.Add(monitor);
        chain = next;
        var kept = previous is { } widened ? next.IndexOf(widened) : -1;
        level = kept > 0 ? kept : 0;
    }

    /// <summary>Mouse wheel up: the next larger rectangle (parent window, then the monitor).</summary>
    public void Widen() => level = Math.Min(level + 1, Math.Max(chain.Count - 1, 0));

    /// <summary>Mouse wheel down: back toward the deepest window under the pointer.</summary>
    public void Narrow() => level = Math.Max(level - 1, 0);
}
