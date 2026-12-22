using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using OpdSimulator.App.Services;
using OpdSimulator.Core.Engine;

namespace OpdSimulator.App.Controls;

internal static class RunPanels
{
    internal static readonly string[] Sections = { "Performance charts", "Patient records", "Team contributions" };

    private static TextBlock Label(string text, bool title = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        Foreground = title ? Brushes.DarkGreen : Brushes.DarkSlateGray,
        FontWeight = title ? FontWeight.SemiBold : FontWeight.Normal,
        FontSize = title ? 16 : 13, Margin = new Thickness(0, title ? 16 : 4, 0, 5)
    };

    internal static IEnumerable<Control> Build(RunVisuals data)
    {
        yield return Label(Sections[0], true);
        foreach (var chart in data.Charts())
        {
            yield return Label(chart.Title, true);
            double scale = chart.Scale;
            foreach (var point in chart.Points)
            {
                yield return Label($"{point.Name}   {chart.Format(point.Value)}");
                yield return new ProgressBar
                {
                    Height = 9, Maximum = scale, Value = point.Value,
                    Foreground = Brushes.SeaGreen, Background = Brushes.Gainsboro
                };
            }
            yield return Label(chart.Caption);
        }

        double duration = data.Duration;
        if (duration > 0)
        {
            yield return Label($"Service Gantt   /   0 to {duration:F0} min", true);
            foreach (var (name, parts) in data.Lanes())
            {
                yield return Label(name);
                yield return new Lane(parts, duration) { Height = 21 };
            }
            yield return Label(RunVisuals.TimelineNote + " Hover for patient and timestamps.");
        }

        yield return Label(Sections[1], true);
        yield return Label(RunVisuals.WaitNote);
        yield return Records(data);
        yield return Label(Sections[2], true);
        foreach (var (name, role) in RunVisuals.Credits)
        {
            yield return Label(name, true);
            yield return Label(role);
        }
    }

    private static Control Records(RunVisuals data)
    {
        var table = new StackPanel();
        var headers = data.Headers;
        Control Row(string[] cells, bool heading)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var value in cells)
                panel.Children.Add(new TextBlock
                {
                    Text = value, Width = 118, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(6),
                    FontWeight = heading ? FontWeight.SemiBold : FontWeight.Normal,
                    TextAlignment = TextAlignment.Right
                });
            return new Border { Child = panel, Background = heading ? Brushes.Honeydew : Brushes.White,
                BorderBrush = Brushes.Gainsboro, BorderThickness = new Thickness(0, 0, 0, 1) };
        }
        var records = data.Patients(wholeMinutes: true).ToArray();
        int page = 0;
        const int size = 25;
        var back = new Button { Content = "Previous" };
        var next = new Button { Content = "Next" };
        var status = Label("");
        void Refresh()
        {
            table.Children.Clear();
            table.Children.Add(Row(headers, true));
            foreach (var cells in records.Skip(page * size).Take(size)) table.Children.Add(Row(cells, false));
            back.IsEnabled = page > 0;
            next.IsEnabled = (page + 1) * size < records.Length;
            status.Text = $"Page {page + 1} of {Math.Max(1, (records.Length + size - 1) / size)}";
        }
        back.Click += (_, _) => { page--; Refresh(); };
        next.Click += (_, _) => { page++; Refresh(); };
        Refresh();
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { back, status, next } },
                new ScrollViewer { Content = table, MaxHeight = 365, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }
            }
        };
    }

    private sealed class Lane(ServiceInterval[] parts, double duration) : Control
    {
        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brushes.Gainsboro, new Rect(Bounds.Size));
            double scale = Bounds.Width / duration;
            int index = 0;
            foreach (var part in parts)
                context.FillRectangle(index++ % 2 == 0 ? Brushes.SeaGreen : Brushes.SteelBlue,
                    new Rect(part.Start * scale, 0, (part.End - part.Start) * scale, Bounds.Height));
        }

        protected override void OnPointerMoved(Avalonia.Input.PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            double time = e.GetPosition(this).X * duration / Bounds.Width;
            var p = parts.FirstOrDefault(i => i.Start <= time && i.End > time);
            ToolTip.SetTip(this, p.Server == null ? "Idle" : $"Patient {p.Patient}   {p.Start:F0} to {p.End:F0} min");
        }
    }
}
