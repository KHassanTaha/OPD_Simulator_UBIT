using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using OpdSimulator.App.Services;
using OpdSimulator.Core.Engine;

namespace OpdSimulator.App.Controls;

/// <summary>Scrollable patient journeys for the displayed run.</summary>
public sealed class JourneyView : ContentControl
{
    /// <summary>Use shared simulation time and one lane per server.</summary>
    public bool ShowServers { get; set; }

    /// <summary>Bind only to a completed result, never to live setup fields.</summary>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = null;
        EnsureChart();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
            EnsureChart();
    }

    private void EnsureChart()
    {
        if (IsVisible && Content is null && DataContext is SimulationResult result)
            Content = Build(new JourneyChart(result, ShowServers));
    }

    private static Control Build(JourneyChart chart)
    {
        var panel = new StackPanel { Spacing = 8 };
        var legend = new WrapPanel();
        foreach (var key in chart.Legend)
            legend.Children.Add(new TextBlock
            {
                Text = "■ " + key.Name, Foreground = Brush.Parse(key.Color),
                FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 18, 0)
            });
        panel.Children.Add(legend);
        panel.Children.Add(new TextBlock { Text = chart.Guidance, TextWrapping = TextWrapping.Wrap });
        var back = new Button { Content = "Previous" };
        var next = new Button { Content = "Next" };
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { back, status, next } });
        var scroll = new ScrollViewer
        {
            MaxHeight = 375, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        panel.Children.Add(scroll);
        int page = 0;
        void Show()
        {
            var current = chart.Page(page);
            var rows = current.Rows;
            double scale = current.Scale;
            var list = new StackPanel { MinWidth = 620, Spacing = 6 };
            back.IsEnabled = page > 0;
            next.IsEnabled = page + 1 < chart.PageCount;
            status.Text = current.Status;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (i % 5 == 0)
                {
                    var axis = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,Auto"), Margin = new Thickness(96, 0, 0, 0) };
                    for (int tick = 0; tick <= 5; tick++)
                    {
                        var label = new TextBlock { Text = $"{current.Start + tick * scale / 5:F0}", FontSize = 12 };
                        Grid.SetColumn(label, tick);
                        axis.Children.Add(label);
                    }
                    list.Children.Add(axis);
                }
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("96,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
                grid.Children.Add(new TextBlock { Text = row.Label, FontWeight = FontWeight.SemiBold });
                var lane = new Lane(row, scale) { Height = 20, ClipToBounds = true };
                Grid.SetColumn(lane, 1);
                grid.Children.Add(lane);
                var detail = new TextBlock { Text = row.Description, FontSize = 12, MaxWidth = 700, HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 4) };
                Grid.SetRow(detail, 1);
                Grid.SetColumn(detail, 1);
                grid.Children.Add(detail);
                list.Children.Add(grid);
            }
            scroll.Content = list;
            scroll.Offset = default;
        }
        back.Click += (_, _) => { page--; Show(); };
        next.Click += (_, _) => { page++; Show(); };
        Show();
        return panel;
    }

    private sealed class Lane(TimelineLane row, double scale) : Control
    {
        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brush.Parse("#DCE4EA"), new Rect(Bounds.Size));
            double unit = Bounds.Width / scale;
            for (int i = 1; i < 5; i++)
                context.FillRectangle(Brushes.Gainsboro, new Rect(i * Bounds.Width / 5, 0, 1, Bounds.Height));
            foreach (var part in row.Parts)
            {
                double x = (part.Start - row.Origin) * unit;
                double width = (part.End - part.Start) * unit;
                context.FillRectangle(Brush.Parse(part.Color), new Rect(x, 0, width, Bounds.Height));
                if (x > 0 && width > 2)
                    context.FillRectangle(Brushes.White, new Rect(x, 0, 1, Bounds.Height));
            }
            if (row.ExitOffset is double exit)
                context.FillRectangle(Brushes.Black, new Rect(Math.Max(0, exit * unit - 2), 0, 2, Bounds.Height));
        }

        protected override void OnPointerMoved(Avalonia.Input.PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            double time = row.Origin + e.GetPosition(this).X * scale / Bounds.Width;
            var part = row.Parts.FirstOrDefault(p => p.Start <= time && p.End > time);
            string tip = part == null ? row.Outcome : $"{part.Caption} min  ({part.End - part.Start:F0} min)";
            if (!Equals(ToolTip.GetTip(this), tip)) ToolTip.SetTip(this, tip);
        }
    }
}
