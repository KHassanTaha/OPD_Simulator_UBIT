using System.Linq;
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;

namespace OpdSimulator.App.Views;

/// <summary>
/// Code-behind for <see cref="GuidePanel"/>: projects the parsed
/// <see cref="GuideBlock"/>s of the selected section onto theme-styled Avalonia
/// controls (block-level XAML templates cannot honour inline bold/code runs).
/// </summary>
public partial class GuidePanel : UserControl
{
    /// <summary>Creates the panel.</summary>
    public GuidePanel()
    {
        InitializeComponent();
        SizeChanged += (_, e) => GuideSplit.ColumnDefinitions[0].Width =
            new GridLength(Math.Clamp(e.NewSize.Width * .32, 160, 286));
    }

    /// <summary>Moves focus to the search box when the guide opens (keyboard contract).</summary>
    public void FocusSearch() => SearchBox?.Focus();

    /// <summary>Subscribes to selection changes so the body re-renders.</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_guide != null) _guide.PropertyChanged -= GuideChanged;
        _guide = DataContext as GuideViewModel;
        if (_guide != null) _guide.PropertyChanged += GuideChanged;
        ScheduleRender();
    }

    private GuideViewModel? _guide;
    private bool _renderPending;

    private void GuideChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(GuideViewModel.Selected) or nameof(GuideViewModel.SearchText))
            ScheduleRender();
    }

    // Search and selection often change together. Render only the latest state.
    private void ScheduleRender()
    {
        if (_renderPending) return;
        _renderPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _renderPending = false;
            if (_guide != null) Render(_guide.Selected, _guide.SearchText);
        });
    }

    private void Render(GuideSection? section, string? query)
    {
        if (Body is null || section is null)
        {
            return;
        }
        Body.Children.Clear();
        Reader.ScrollToHome();
        string? needle = string.IsNullOrWhiteSpace(query) ? null : query.Trim();

        // The pinned title already displays the first heading of each section.
        foreach (var block in section.Blocks.SkipWhile((block, index) =>
                     index == 0 && block.Kind == GuideBlockKind.Heading))
        {
            Body.Children.Add(block.Kind switch
            {
                GuideBlockKind.Heading => Heading(block, needle),
                GuideBlockKind.Paragraph => Paragraph(block.Runs, null, needle),
                GuideBlockKind.Bullet => Paragraph(block.Runs, "•  ", needle),
                GuideBlockKind.Numbered => Paragraph(block.Runs, block.Marker + ". ", needle),
                GuideBlockKind.Code => Code(block.Text),
                GuideBlockKind.Table => Table(block.Rows ?? Array.Empty<IReadOnlyList<string>>()),
                GuideBlockKind.Quote => Quote(block.Runs, needle),
                _ => new Separator { Margin = new Thickness(0, 4, 0, 4) },
            });
        }
    }

    private static TextBlock Heading(GuideBlock block, string? query)
    {
        var text = new TextBlock
        {
            FontSize = block.Level switch { 1 => 20, 2 => 17, _ => 14 },
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush("BrushTextPrimary"),
            Margin = new Thickness(0, block.Level >= 2 ? 6 : 0, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        };
        AddRuns(text, block.Runs, query);
        return text;
    }

    private static TextBlock Paragraph(IReadOnlyList<InlineRun> runs, string? prefix, string? query)
    {
        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("BrushTextPrimary"),
        };
        if (prefix is not null)
        {
            text.Inlines!.Add(new Run(prefix));
        }
        AddRuns(text, runs, query);
        return text;
    }

    /// <summary>
    /// Appends inline runs, splitting each on the active search term so a match
    /// is visibly highlighted (FR-UI-18). Matching is case-insensitive and the
    /// query may span a run boundary only in the plain-text case, which is the
    /// common one for the manual.
    /// </summary>
    private static void AddRuns(TextBlock text, IReadOnlyList<InlineRun> runs, string? query)
    {
        foreach (var run in runs)
        {
            var style = run.Style;
            if (string.IsNullOrEmpty(query))
            {
                text.Inlines!.Add(Styled(run.Text, style, highlight: false));
                continue;
            }

            int start = 0;
            while (start < run.Text.Length)
            {
                int index = run.Text.IndexOf(query, start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    text.Inlines!.Add(Styled(run.Text[start..], style, highlight: false));
                    break;
                }
                if (index > start)
                {
                    text.Inlines!.Add(Styled(run.Text[start..index], style, highlight: false));
                }
                text.Inlines!.Add(Styled(run.Text.Substring(index, query.Length), style, highlight: true));
                start = index + query.Length;
            }
        }
    }

    private static Run Styled(string text, InlineStyle style, bool highlight)
    {
        var run = new Run(text);
        if (style == InlineStyle.Bold)
        {
            run.FontWeight = FontWeight.SemiBold;
        }
        else if (style == InlineStyle.Code)
        {
            run.FontFamily = new FontFamily("Consolas, Courier New, monospace");
        }

        if (highlight)
        {
            run.Background = Brush("BrushSelection");
            run.FontWeight = FontWeight.SemiBold;
        }
        return run;
    }

    private static Border Code(string text)
        => new()
        {
            Background = Brush("BrushBackgroundAlt"),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Child = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brush("BrushTextPrimary"),
            },
        };

    /// <summary>
    /// Renders a block quote as a muted, italic paragraph against a left rule —
    /// the manual uses quotes for notes and pointers.
    /// </summary>
    private static Border Quote(IReadOnlyList<InlineRun> runs, string? query)
    {
        var text = Paragraph(runs, null, query);
        text.FontStyle = FontStyle.Italic;
        text.Foreground = Brush("BrushTextSecondary");
        return new Border
        {
            BorderBrush = Brush("BrushAccentInfo"),
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(10, 2, 0, 2),
            Margin = new Thickness(0, 2, 0, 2),
            Child = text,
        };
    }

    /// <summary>
    /// Renders a markdown table as a grid: the first row is the header, every
    /// cell wraps, and a hairline border separates the rows. Built in code
    /// because the column count comes from the document (D-266).
    /// </summary>
    private static Grid Table(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var grid = new Grid
        {
            Margin = new Thickness(0, 4, 0, 4),
        };

        int columns = rows.Count == 0 ? 0 : rows.Max(r => r.Count);
        for (int c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (int r = 0; r < rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < columns; c++)
            {
                string text = c < rows[r].Count ? rows[r][c] : string.Empty;
                var cell = new Border
                {
                    BorderBrush = Brush("BrushBorderDefault"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(8, 5, 8, 5),
                    Child = new TextBlock
                    {
                        Text = text,
                        TextWrapping = TextWrapping.Wrap,
                        FontWeight = r == 0 ? FontWeight.SemiBold : FontWeight.Normal,
                        Foreground = Brush("BrushTextPrimary"),
                    },
                };
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        return grid;
    }

    private static IBrush? Brush(string key)
        => Application.Current?.Resources.TryGetResource(key, null, out var value) == true && value is IBrush brush
            ? brush
            : null;
}
