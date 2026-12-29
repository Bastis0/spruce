using System.Text;
using System.Text.RegularExpressions;

namespace Spruce.Linux.Manual;

public enum ManualKind { Heading, Paragraph, Bullet, Number, Table }

public sealed record ManualRun(string Text, bool Bold = false, bool Code = false);

/// <summary><paramref name="Marker"/> is "1." and so on for numbered items; <paramref name="Rows"/> only for tables, the head first.</summary>
public sealed record ManualBlock(ManualKind Kind, IReadOnlyList<ManualRun> Runs,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<ManualRun>>>? Rows = null, string? Marker = null);

public sealed record ManualChapter(string Title, IReadOnlyList<ManualBlock> Blocks);

/// <summary>
/// The few Markdown forms of docs/linux/anleitung.md: <c>#</c> to <c>###</c>, paragraphs, <c>-</c> and <c>1.</c> lists,
/// tables, bold and code. A test keeps the manual within them.
/// </summary>
public static partial class ManualDocument
{
    [GeneratedRegex(@"\*\*(.+?)\*\*|`([^`]+)`")]
    private static partial Regex Marked();

    [GeneratedRegex(@"^(\d+\.) (.*)$")]
    private static partial Regex Numbered();

    public static string BuiltInText()
    {
        using var stream = typeof(ManualDocument).Assembly.GetManifestResourceStream("anleitung.md")
            ?? throw new InvalidOperationException("Das Handbuch fehlt im Programm.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>One chapter per <c>##</c>; what stands before the first belongs to a chapter named by <c>#</c>.</summary>
    public static IReadOnlyList<ManualChapter> Parse(string markdown)
    {
        var chapters = new List<ManualChapter>();
        var title = "";
        var blocks = new List<ManualBlock>();
        var rows = new List<IReadOnlyList<IReadOnlyList<ManualRun>>>();
        var text = new StringBuilder(); // the paragraph or list item being read
        var kind = ManualKind.Paragraph;
        string? marker = null;

        void EndBlock()
        {
            if (text.Length > 0) blocks.Add(new ManualBlock(kind, Runs(text.ToString()), Marker: marker));
            text.Clear();
            (kind, marker) = (ManualKind.Paragraph, null);
            if (rows.Count > 0) blocks.Add(new ManualBlock(ManualKind.Table, [], rows.ToList()));
            rows.Clear();
        }

        void EndChapter()
        {
            EndBlock();
            if (title.Length > 0 || blocks.Count > 0) chapters.Add(new ManualChapter(title, blocks.ToList()));
            blocks.Clear();
        }

        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                EndChapter();
                title = line[3..];
            }
            else if (line.StartsWith("# ", StringComparison.Ordinal)) title = line[2..];
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                EndBlock();
                blocks.Add(new ManualBlock(ManualKind.Heading, Runs(line[4..])));
            }
            else if (line.StartsWith('|'))
            {
                if (rows.Count == 0) EndBlock();
                if (line.Trim('|', '-', ':', ' ').Length == 0) continue; // the line under the head
                rows.Add(line.Trim('|').Split('|').Select(cell => Runs(cell.Trim())).ToList());
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                EndBlock();
                (kind, marker) = (ManualKind.Bullet, null);
                text.Append(line[2..]);
            }
            else if (Numbered().Match(line) is { Success: true } item)
            {
                EndBlock();
                (kind, marker) = (ManualKind.Number, item.Groups[1].Value);
                text.Append(item.Groups[2].Value);
            }
            else if (line.Length == 0) EndBlock();
            else
            {
                if (rows.Count > 0) EndBlock();
                if (text.Length > 0) text.Append(' ');
                text.Append(line);
            }
        }
        EndChapter();
        return chapters;
    }

    private static IReadOnlyList<ManualRun> Runs(string text)
    {
        var runs = new List<ManualRun>();
        var from = 0;
        foreach (Match match in Marked().Matches(text))
        {
            if (match.Index > from) runs.Add(new ManualRun(text[from..match.Index]));
            runs.Add(match.Groups[1].Success
                ? new ManualRun(match.Groups[1].Value, Bold: true)
                : new ManualRun(match.Groups[2].Value, Code: true));
            from = match.Index + match.Length;
        }
        if (from < text.Length) runs.Add(new ManualRun(text[from..]));
        return runs;
    }
}
