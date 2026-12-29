using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace Spruce.Linux.Manual;

/// <summary>The manual inside the program: chapters on the left, the text on the right. No network, no other program.</summary>
public partial class ManualWindow : Window
{
    private readonly IReadOnlyList<ManualChapter> chapters = ManualDocument.Parse(ManualDocument.BuiltInText());
    private readonly ListBox nav;
    private readonly StackPanel page;

    public ManualWindow()
    {
        AvaloniaXamlLoader.Load(this);
        nav = this.FindControl<ListBox>("Nav")!;
        page = this.FindControl<StackPanel>("Page")!;
        var scroll = this.FindControl<ScrollViewer>("Scroll")!;
        this.FindControl<Button>("CloseButton")!.Click += (_, _) => Close();

        nav.ItemsSource = chapters.Select(c => c.Title).ToList();
        nav.SelectionChanged += (_, _) =>
        {
            if (nav.SelectedIndex < 0) return;
            Fill(chapters[nav.SelectedIndex]);
            scroll.Offset = default;
        };
        ShowChapter(0);
        Opened += (_, _) => nav.Focus();
    }

    public void ShowChapter(int index)
    {
        nav.SelectedIndex = Math.Clamp(index, 0, chapters.Count - 1);
        Fill(chapters[nav.SelectedIndex]); // the event does not fire while the window is not yet shown
    }

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void Fill(ManualChapter chapter)
    {
        page.Children.Clear();
        page.Children.Add(Text([new ManualRun(chapter.Title)], "page"));
        foreach (var block in chapter.Blocks)
        {
            page.Children.Add(block.Kind switch
            {
                ManualKind.Heading => Text(block.Runs, "title"),
                ManualKind.Bullet => Item("•", block.Runs),
                ManualKind.Number => Item(block.Marker!, block.Runs),
                ManualKind.Table => Table(block.Rows!),
                _ => Text(block.Runs),
            });
        }
    }

    private static SelectableTextBlock Text(IReadOnlyList<ManualRun> runs, string? style = null)
    {
        var text = new SelectableTextBlock { Inlines = [] };
        if (style is not null) text.Classes.Add(style);
        foreach (var part in runs)
        {
            var run = new Run(part.Text);
            if (part.Bold) run.FontWeight = FontWeight.SemiBold;
            if (part.Code) run.FontFamily = new FontFamily("monospace");
            text.Inlines!.Add(run);
        }
        return text;
    }

    private static Control Item(string marker, IReadOnlyList<ManualRun> runs)
    {
        var text = Text(runs);
        Grid.SetColumn(text, 1);
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("24,*"),
            Children = { new TextBlock { Text = marker }, text },
        };
    }

    private static Control Table(IReadOnlyList<IReadOnlyList<IReadOnlyList<ManualRun>>> rows)
    {
        var grid = new Grid { Margin = new Thickness(0, 4) };
        // wider where more is written, but no column starves
        for (var column = 0; column < rows[0].Count; column++)
        {
            var longest = rows.Max(row => column < row.Count ? row[column].Sum(run => run.Text.Length) : 0);
            grid.ColumnDefinitions.Add(new ColumnDefinition(Math.Clamp(longest, 14, 45), GridUnitType.Star));
        }
        for (var r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var c = 0; c < rows[r].Count && c < grid.ColumnDefinitions.Count; c++)
            {
                var text = Text(rows[r][c]);
                if (r == 0) text.FontWeight = FontWeight.SemiBold;
                var cell = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 5, 14, 5), Child = text };
                cell[!Border.BorderBrushProperty] = cell.GetResourceObservable("BorderBrush").ToBinding();
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }
        return grid;
    }
}
