namespace OpdSimulator.App.ViewModels;

using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using Serilog;

/// <summary>
/// Drives the Input Analysis tab (Phase 6C). The tab is an empty state until a
/// data file is uploaded and analysed; when one is, it hosts the P1 input
/// charts — histogram + fitted PDF overlay (6c.2), chi-square observed-vs-
/// expected bars (6c.3), and the per-server utilisation chart (6c.4) — each
/// in its own <see cref="OpdSimulator.App.Controls.ChartCard"/>. Chart data is
/// prepared on the background thread; the chart controls themselves are created
/// on the UI thread (G5).
/// </summary>
/// <remarks>
/// A generation counter guards against a stale background apply overwriting a
/// newer one: every <see cref="ApplyAsync"/> bumps the generation and only the
/// apply posted by the most recent generation is applied. The synchronous
/// <see cref="Apply"/> path exists for wiring/tests; chart controls are tiny
/// numbers of small LiveCharts controls, so building them on the caller's
/// thread is safe.
/// </remarks>
public partial class InputAnalysisViewModel : ObservableObject
{
    /// <summary>
    /// The exact wording of the tab's empty state (shown until a data file is
    /// loaded); asserted verbatim by the UI test.
    /// </summary>
    public string EmptyMessage { get; } = "Load a data file to see fit analysis.";

    /// <summary>
    /// True while no analysed data exists yet; false once a usable data file
    /// is loaded and the chart cards are populated.
    /// </summary>
    [ObservableProperty]
    private bool _isEmpty = true;

    /// <summary>
    /// Inverse of <see cref="IsEmpty"/>, provided so the view can bind the
    /// chart stack without a negating converter.
    /// </summary>
    public bool HasData => !IsEmpty;

    /// <summary>The chart cards shown in the "has data" state, in fit order.</summary>
    public ObservableCollection<InputAnalysisChartViewModel> Charts { get; } = new();

    private int _generation;

    partial void OnIsEmptyChanged(bool value) => OnPropertyChanged(nameof(HasData));

    /// <summary>
    /// Refreshes the charts from the current binding and distribution choices
    /// on the background thread (G5): number crunching happens off the UI
    /// thread, then the card view models — including their LiveCharts controls —
    /// are built on the UI thread. Thread-safe: call from the UI thread.
    /// </summary>
    public void ApplyAsync(
        DataBindingResult? binding,
        string interArrivalFamily,
        IReadOnlyList<StageServiceFamily> serviceFamilies,
        double alpha,
        OpdSimulator.Data.Fitting.FittingTimeUnit unit = OpdSimulator.Data.Fitting.FittingTimeUnit.Minutes,
        DataFitCaptions? dataFit = null)
    {
        int generation = ++_generation;
        Task.Run(() =>
        {
            var prepared = Prepare(binding, interArrivalFamily, serviceFamilies, alpha, unit, dataFit);
            Dispatcher.UIThread.Post(() =>
            {
                if (generation == _generation)
                {
                    ApplyPrepared(prepared);
                }
                else
                {
                    Log.Warning("Input Analysis refresh superseded by a newer apply; dropping stale chart data");
                }
            });
        });
    }

    /// <summary>
    /// Synchronous refresh used by tests and for immediate updates: computes the
    /// chart data and builds the cards on the caller's thread (the UI thread in
    /// production wiring paths).
    /// </summary>
    public void Apply(
        DataBindingResult? binding,
        string interArrivalFamily,
        IReadOnlyList<StageServiceFamily> serviceFamilies,
        double alpha,
        OpdSimulator.Data.Fitting.FittingTimeUnit unit = OpdSimulator.Data.Fitting.FittingTimeUnit.Minutes,
        DataFitCaptions? dataFit = null)
    {
        ++_generation;
        ApplyPrepared(Prepare(binding, interArrivalFamily, serviceFamilies, alpha, unit, dataFit));
    }

    /// <summary>
    /// Applies already-prepared chart data onto the cards (UI thread). Also
    /// supersedes any in-flight background apply so the sync path wins. Each
    /// data item builds the matching chart control into the same card slot:
    /// histogram data → column + fitted-line chart, chi-square data → paired
    /// observed/expected bars (6c.3).
    /// </summary>
    public void ApplyPrepared(IReadOnlyList<IInputChartData> charts)
    {
        ++_generation;
        Charts.Clear();
        foreach (var data in charts)
        {
            var chart = data switch
            {
                HistogramChartData histogram => ChartControlBuilder.Build(histogram),
                ChiSquareChartData chiSquare => ChartControlBuilder.BuildChiSquareChart(chiSquare),
                _ => null,
            };
            var test = data as ChiSquareChartData;
            Charts.Add(new InputAnalysisChartViewModel(data.Title, data.Caption, data.HasSeries, chart)
            {
                Working = test?.Explanation ?? "",
                Rejected = test?.Rejected ?? false
            });
        }
        IsEmpty = Charts.Count == 0;
    }

    /// <summary>
    /// Pure, backgroundable projection: fits + chart data, no UI types. Each
    /// fit yields its histogram card (6c.2) followed by its chi-square card
    /// (6c.3); a fit that produced no chi-square verdict — where fitting
    /// itself failed — emits only the histogram card's empty state.
    /// </summary>
    private static IReadOnlyList<IInputChartData> Prepare(
        DataBindingResult? binding,
        string interArrivalFamily,
        IReadOnlyList<StageServiceFamily> serviceFamilies,
        double alpha,
        OpdSimulator.Data.Fitting.FittingTimeUnit unit,
        DataFitCaptions? dataFit)
    {
        var winners = dataFit ?? DataFitCaptions.Empty;
        var charts = new List<IInputChartData>();
        foreach (var fit in InputAnalysisService.FitAll(binding, interArrivalFamily, serviceFamilies, alpha, unit))
        {
            // FitAll labels the arrival card "Inter-arrival" and each service card
            // "{stage} service". Match on those labels so the caption names the
            // winner for THIS series, never another stage's.
            DataFitCaption? winner = fit.Label == InputAnalysisService.InterArrivalSeriesLabel
                ? winners.InterArrival
                : winners.Stages.TryGetValue(StageNameFromLabel(fit.Label), out var stageWinner)
                    ? stageWinner
                    : null;
            charts.Add(InputAnalysisService.BuildHistogram(fit, winner));
            if (fit.ChiSquare is not null)
            {
                charts.Add(InputAnalysisService.BuildChiSquareChart(fit));
            }
        }
        return charts;
    }

    /// <summary>Strips the " service" suffix from a per-stage fit label.</summary>
    /// <param name="label">The fit label, e.g. "Reception service".</param>
    private static string StageNameFromLabel(string label) =>
        label.EndsWith(" service", StringComparison.Ordinal) ? label[..^" service".Length] : label;
}