namespace OpdSimulator.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using OpdSimulator.App.Services;
using SkiaSharp;

/// <summary>
/// One chart ready for LiveCharts2: a title plus the series and axes the
/// <c>CartesianChart</c> control binds to. Built from the pure
/// <see cref="ChartsData"/> records so the conversion (histogram bins to
/// column series, fitted density to a line overlay) is a plain projection.
/// </summary>
public sealed class ChartViewModel : ChartWidgetBase
{
    private ChartViewModel(bool hasData, string title, IEnumerable<ISeries> series, IEnumerable<Axis> xAxes, IEnumerable<Axis> yAxes)
        : base(hasData, title, series, xAxes, yAxes)
    {
    }

    /// <summary>
    /// Builds a categorical chart: one column series per source series, plus
    /// line overlays for continuous reference series ("Fitted distribution",
    /// "Stage average"). Per-bar imbalance highlighting (FR-STAT-7) paints the
    /// flagged bars with the error colour.
    /// </summary>
    /// <param name="data">Pure chart data.</param>
    /// <param name="primary">Primary (observed) colour.</param>
    /// <param name="accent">Accent (expected/fitted) colour.</param>
    /// <param name="error">Error colour for imbalanced bars.</param>
    public static ChartViewModel FromCategorical(CategoricalChartData data, SKColor primary, SKColor accent, SKColor error)
    {
        if (data.Series.Count == 0)
        {
            return Empty(data.Title);
        }

        var series = new List<ISeries>();
        foreach (var s in data.Series)
        {
            if (s.Name == "Fitted distribution" || s.Name == "Stage average")
            {
                var line = new LineSeries<double>
                {
                    Name = s.Name,
                    Values = s.Values,
                    Stroke = new SolidColorPaint(accent, 2),
                    Fill = null,
                    GeometrySize = 0,
                    LineSmoothness = 0,
                };
                ConfigureSeries(line);
                series.Add(line);
                continue;
            }

            var column = new ColumnSeries<double>
            {
                Name = s.Name,
                Values = s.Values,
                Fill = new SolidColorPaint(s.Name == "Expected" ? accent : primary),
                MaxBarWidth = 22,
            };
            ConfigureSeries(column);

            // FR-STAT-7: a stage whose servers differ by more than 0.15 is
            // imbalanced — paint its bars in the error colour so the chart is
            // honest at a glance (the metrics table carries the numbers).
            if (data.Imbalanced is { } imbalanced && imbalanced.Length == s.Values.Count)
            {
                column.WhenPointMeasured = point =>
                {
                    if (point.Visual is null || point.Index >= imbalanced.Length)
                    {
                        return;
                    }

                    if (imbalanced[point.Index])
                    {
                        point.Visual.Fill = new SolidColorPaint(error);
                        point.Visual.Stroke = new SolidColorPaint(error, 2);
                    }
                };
            }

            series.Add(column);
        }

        return new ChartViewModel(
            true,
            data.Title,
            series,
            new[] { new Axis { Labels = data.Categories.ToArray() } },
            new[] { DefaultYAxis() });
    }

    /// <summary>Builds an X/Y line chart (e.g. queue length over time per stage).</summary>
    public static ChartViewModel FromLine(LineChartData data, SKColor primary)
    {
        if (data.X.Count == 0)
        {
            return Empty(data.Title);
        }

        var line = new LineSeries<double>
        {
            Name = data.SeriesName,
            Values = data.Y,
            Stroke = new SolidColorPaint(primary, 2),
            Fill = null,
            GeometrySize = 0,
            LineSmoothness = 0,
        };
        ConfigureSeries(line);

        return new ChartViewModel(
            true,
            data.Title,
            new[] { line },
            new[] { new Axis { Labeler = v => v.ToString("0") } },
            new[] { DefaultYAxis() });
    }

    /// <summary>An empty-placed holder so the tab keeps a stable item count.</summary>
    public static ChartViewModel Empty(string title)
        => new(false, title, Array.Empty<ISeries>(), new[] { DefaultYAxis() }, new[] { DefaultYAxis() });

    private static Axis DefaultYAxis()
        => new() { Labeler = v => v.ToString("0.##", CultureInfo.InvariantCulture) };
}

/// <summary>The two chart tabs of the results panel (FR-UI-4 P1/P2).</summary>
public sealed class ChartsPanelViewModel : ViewModelBase
{
    private readonly SKColor _primary;
    private readonly SKColor _accent;
    private readonly SKColor _error;

    /// <summary>Gets the charts presented on the "Input analysis" tab.</summary>
    public ObservableCollection<ChartViewModel> InputCharts { get; } = new();

    /// <summary>Gets the charts presented on the "Simulation run" tab.</summary>
    public ObservableCollection<ChartViewModel> RunCharts { get; } = new();

    /// <summary>Gets whether the run dropped any chart data.</summary>
    public bool HasCharts => InputCharts.Count > 0 || RunCharts.Count > 0;

    /// <summary>Gets the inverse of <see cref="HasCharts"/> for the empty state overlay.</summary>
    public bool ShowEmpty => !HasCharts;

    /// <summary>Creates the panel with the theme-derived chart colours.</summary>
    public ChartsPanelViewModel(SKColor primary, SKColor accent, SKColor error)
    {
        _primary = primary;
        _accent = accent;
        _error = error;
    }

    /// <summary>
    /// Creates the panel with the palette colours resolved from ChartTheme.axaml
    /// (aliases → Theme.axaml, the single source per AGENTS §16.3, D-086),
    /// falling back to the baked palette values when running outside an
    /// initialised application (tests).
    /// </summary>
    public static ChartsPanelViewModel ForResources()
        => new(ResolveColor("ColorChartSeriesPrimary",
                ResolveColor("ColorBrandGreen", new SKColor(0x1B, 0x7A, 0x4C))),
            ResolveColor("ColorChartSeriesAccent",
                ResolveColor("ColorAccentInfo", new SKColor(0x0B, 0x72, 0x85))),
            ResolveColor("ColorChartError",
                ResolveColor("ColorError", new SKColor(0xB3, 0x26, 0x1E))));

    private static SKColor ResolveColor(string key, SKColor fallback)
    {
        if (Avalonia.Application.Current?.Resources.TryGetResource(key, null, out var value) == true
            && value is Avalonia.Media.Color color)
        {
            return new SKColor(color.R, color.G, color.B, color.A);
        }
        return fallback;
    }

    /// <summary>Rebuilds every chart from the last run's data.</summary>
    public void SetCharts(ChartsData? data)
    {
        InputCharts.Clear();
        RunCharts.Clear();

        if (data is not null)
        {
            InputCharts.Add(ChartViewModel.FromCategorical(data.InterArrivalHistogram, _primary, _accent, _error));
            foreach (var service in data.ServiceHistograms)
            {
                InputCharts.Add(ChartViewModel.FromCategorical(service, _primary, _accent, _error));
            }
            InputCharts.Add(ChartViewModel.FromCategorical(data.ChiSquare, _primary, _accent, _error));
            InputCharts.Add(ChartViewModel.FromCategorical(data.Utilisation, _primary, _accent, _error));

            foreach (var line in data.QueueOverTime)
            {
                RunCharts.Add(ChartViewModel.FromLine(line, _primary));
            }
            foreach (var waiting in data.WaitingHistograms)
            {
                RunCharts.Add(ChartViewModel.FromCategorical(waiting, _primary, _accent, _error));
            }
        }

        OnPropertyChanged(nameof(HasCharts));
        OnPropertyChanged(nameof(ShowEmpty));
    }

    /// <summary>Clears both tabs (reset).</summary>
    public void Clear()
    {
        InputCharts.Clear();
        RunCharts.Clear();
        OnPropertyChanged(nameof(HasCharts));
        OnPropertyChanged(nameof(ShowEmpty));
    }
}