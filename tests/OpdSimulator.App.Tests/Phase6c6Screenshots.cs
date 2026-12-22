using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Avalonia;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 6c.6 gate evidence (feat/milestone-6c-input-analysis-charts): the three
/// consolidated screenshots describing the finished 6C chart suite. Each test
/// drives the real <see cref="MainWindow"/> through the same seam
/// <see cref="MainViewModel"/> uses and saves one frame into
/// <c>logs/screenshots/</c>:
/// <list type="bullet">
/// <item><c>phase-6c-input-analysis.png</c> — Input tab: histogram +
/// fitted-PDF card and chi-square observed-vs-expected card per fit.</item>
/// <item><c>phase-6c-results-all.png</c> — Simulation tab after a real engine
/// run with the sample multi-stage clinic loaded: all seven widgets (metrics,
/// utilisation, queue length, waiting-time histogram, chi-square, simulation
/// verification, analytical validation, trace) in one frame.</item>
/// <item><c>phase-6c-widget-toggled.png</c> — same run with the "Customise
/// results" picker open and one widget (waiting-time history) switched off.</item>
/// </list>
/// </summary>
public class Phase6c6Screenshots
{
    [AvaloniaFact]
    public void Render_InputAnalysisOneFrame_SavePhase6cInputAnalysisPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 2000; // 4 cards (2 histograms + 2 chi-square) fit vertically
        window.Show();
        try
        {
            if (window.DataContext is not MainViewModel main)
            {
                throw new InvalidOperationException("MainWindow must expose a MainViewModel DataContext");
            }

            var binding = DataAnalyzer.Analyze(SamplePath("sample_patients.csv"));
            Assert.True(binding.IsUsable, "the sample CSV must analyse cleanly for the screenshot");
            // Phase 7D: the fit analysis lives inside the Input tab, which only
            // renders it once a file is loaded.
            main.InputTab.SetLoadedFile(binding);
            main.InputAnalysis.Apply(binding, "Exponential", TestStageFamilies.AllExponential(binding), 0.05);
            Assert.Equal(4, main.InputAnalysis.Charts.Count); // histogram + chi-square per fit
            Assert.Equal("Chi-square: Inter-arrival", main.InputAnalysis.Charts[1].Title);
            Assert.Equal("Chi-square: Screening service", main.InputAnalysis.Charts[3].Title);
            Assert.All(main.InputAnalysis.Charts, c => Assert.NotNull(c.ChartContent));

            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            tabs.SelectedIndex = 1; // Input
            window.UpdateLayout();

            var frame = Capture(window, "phase-6c-input-analysis.png");
            Assert.True(frame >= 512, "input-analysis frame missing or suspiciously small");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Render_ResultsAllWidgetsFromRealRun_SavePhase6cResultsAllPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 6200; // every widget, including the event trace, fits one frame
        window.Show();
        try
        {
            if (window.DataContext is not MainViewModel main)
            {
                throw new InvalidOperationException("MainWindow must expose a MainViewModel DataContext");
            }

            string[] originalWidgets = ForceAllWidgetsVisible(main.Results);
            try
            {
                (var outcome, _) = RunRealThreeStage(main);

                // Scroll-viewer content realises during layout; the widget stack
                // is not in the visual tree until a layout pass runs.
                window.UpdateLayout();

                AssertWidgetsFromRealRun(main, outcome);
                AssertAllWidgetsInsideOneFrame(window);

                long frame = Capture(window, "phase-6c-results-all.png");
                Assert.True(frame >= 512, "results-all frame missing or suspiciously small");
            }
            finally
            {
                RestoreVisibility(main.Results, originalWidgets);
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Render_WidgetToggledOffWithPickerOpen_SavePhase6cWidgetToggledPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 6200;
        window.Show();
        try
        {
if (window.DataContext is not MainViewModel main)
            {
                throw new InvalidOperationException("MainWindow must expose a MainViewModel DataContext");
            }

            string[] originalWidgets = ForceAllWidgetsVisible(main.Results);
            try
            {
                (var outcome, _) = RunRealThreeStage(main);

                // Open the "Customise results" picker and switch one widget off —
                // the TwoWay checkbox follows the view-model flag (FR-UI-14).
                var panel = window.GetVisualDescendants().OfType<ResultsPanel>().Single();
                var picker = panel.GetVisualDescendants().OfType<Border>()
                    .Single(b => string.Equals(b.Name, "WidgetPicker", StringComparison.Ordinal));
                picker.IsVisible = true;
                main.Results.ToggleWidget("waitHistogram");
                Assert.False(main.Results.ShowWaitHistogram);
                Assert.DoesNotContain("waitHistogram", main.Results.VisibleWidgets);

                window.UpdateLayout();
                var waitBox = picker.GetVisualDescendants().OfType<CheckBox>()
                    .Single(c => string.Equals(c.Content?.ToString(), "Wait histogram", StringComparison.Ordinal));
                Assert.False(waitBox.IsChecked, "the picker checkbox must mirror the toggled-off widget");

                // The widget itself must be hidden from the view (not just the flag).
                var waitCard = panel.GetVisualDescendants().OfType<TextBlock>()
                    .Single(t => t.Text == "Waiting-time distribution")
                    .GetVisualAncestors().OfType<Border>().First(); // nearest ancestor Border IS the widget card
                Assert.False(waitCard.IsVisible, "the wait-histogram card must disappear when its widget is off");

                long frame = Capture(window, "phase-6c-widget-toggled.png");
                Assert.True(frame >= 512, "widget-toggled frame missing or suspiciously small");
            }
            finally
            {
                RestoreVisibility(main.Results, originalWidgets);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static readonly string[] WidgetKeys =
    {
        "metrics", "chiSquare",
        "utilisation", "queueLength", "waitHistogram", "simulationVerification",
        "analyticalValidation",
    };

    /// <summary>
    /// The results screenshots must show a stable all-widgets frame regardless of
    /// the developer machine's real <c>ui.json</c> (FR-UI-14 preferences are
    /// persisted per-user and MainViewModel loads them), so this test forces
    /// every widget visible for the capture and restores the original set in
    /// <c>finally</c> — leaving the machine's preferences exactly as they were.
    /// </summary>
    private static string[] ForceAllWidgetsVisible(ResultsPanelViewModel results)
    {
        string[] original = results.VisibleWidgets.ToArray();
        foreach (string key in WidgetKeys)
        {
            if (!results.VisibleWidgets.Contains(key))
            {
                results.ToggleWidget(key);
            }
        }

        return original;
    }

    private static void RestoreVisibility(ResultsPanelViewModel results, string[] original)
    {
        foreach (string key in WidgetKeys)
        {
            if (original.Contains(key) != results.VisibleWidgets.Contains(key))
            {
                results.ToggleWidget(key);
            }
        }
    }

    /// <summary>
    /// Runs a stable manual three-stage clinic (Reception 1 / Screening 2 /
    /// Doctor 3, exponential arrivals λ=0.1/min) against the loaded sample data,
    /// so the chi-square table and the data preview both carry real content.
    /// </summary>
    private static (RunOutcome Outcome, DataBindingResult Binding) RunRealThreeStage(MainViewModel main)
    {
        var binding = DataAnalyzer.Analyze(SamplePath("sample_3stage_clinic.csv"));
        Assert.True(binding.IsUsable, "the multi-stage sample must analyse cleanly");

        var config = new ConfigPanelViewModel();
        config.ParametersIsOptionalEnabled = true;
        // λ=0.5 gives all four verified series enough samples (≥ 20) for the
        // five-expected-per-bin chi-square test; λ=0.1 produced only 8 inter-arrival
        // samples in a clinic day, so every verification card legitimately fell back
        // to its "too few observations" note.
        config.ManualLambda.Value = "0.5";
        config.ManualMuPerStage.Value = "0.8, 0.5, 0.4";
        config.StageRows[0].Servers.Value = "1";
        config.StageRows[1].Servers.Value = "2";
        config.StageRows[2].Servers.Value = "3";

        // The same SimulationParameters production hands the widgets, so this frame is
        // wired from the real configured specs rather than a reconstructed stand-in.
        var parameters = config.TryBuildRunParameters()!;
        var outcome = SimulationCoordinator.Run(parameters, binding);
        Assert.Null(outcome.Error);
        Assert.NotNull(outcome.Result);
        Assert.Equal(3, outcome.Result!.StageMetrics.Count);

        main.Results.StartRun();
        main.Results.CompleteRun(outcome);

        // Phase 8B: the production completion path also verifies the engine's
        // generated output samples; mirror it here so the seventh widget carries
        // real content in the frame (RunRealThreeStage bypasses OnRunRequested).
        main.SimulationVerification.Apply(
            outcome.Result,
            config.InterArrivalDistribution ?? "Exponential",
            parameters.ServiceFamilies,
            0.05);

        // Phase 8C: exercise the analytical-validation production path too. This
        // run is transient, so the steady-state guard (D-137) leaves the widget
        // on its explanatory empty state — which is the assertion below.
        main.AnalyticalValidation.Apply(
            outcome.Result,
            config.InterArrivalDistribution ?? "Exponential",
            parameters.ServiceFamilies.Select(spec => spec.Family.ToString()).ToList(),
            outcome.Result.StageMetrics.Select(m => (m.ArrivalRate, m.ServiceRate, m.ServerCount)).ToList());
        return (outcome, binding);
    }

    /// <summary>
    /// Proves every one of the seven widget cards is realised after the run
    /// wiring and carries its expected content (the screenshot is evidence, the
    /// asserts are the proof). Seven carry real data; the analytical-validation
    /// card intentionally shows its documented empty state because this run is a
    /// transient clinic day (D-137). Phase 7D removed the data-preview widget
    /// from this panel; Phase 8B added the simulation-verification widget;
    /// Phase 8C added the analytical-validation widget.
    /// </summary>
    private static void AssertWidgetsFromRealRun(MainViewModel main, RunOutcome outcome)
    {
        var r = main.Results;

        // 1. Metrics table (system totals + 3 stage rows).
        Assert.Equal(6, r.SystemMetrics.Count);
        Assert.Equal(3, r.StageRows.Count);

        // 2. Per-server utilisation, Phase 8M shape (D-160): 3 stages = 3
        // ColumnSeries (one per stage, stage-coloured) + 3 ScatterSeries
        // (amber outlier overlay, one per stage) + 3 equal-share reference
        // lines. The pre-8M shape was 6 per-server ColumnSeries, whose
        // null-heavy category values were what thinned the X axis out.
        Assert.True(r.HasUtilisationChart);
        var utilisation = r.UtilisationChart as CartesianChart
            ?? throw new InvalidOperationException("UtilisationChart must be a CartesianChart");
        Assert.Equal(9, utilisation.Series.Count());
        Assert.Equal(3, utilisation.Series.OfType<ColumnSeries<double?>>().Count());
        Assert.Equal(3, utilisation.Series.OfType<ScatterSeries<double?>>().Count());
        Assert.Equal(3, utilisation.Series.OfType<LineSeries<double?>>().Count());

        // 3. Queue length over time (one line per stage).
        Assert.True(r.HasQueueLengthChart);
        var queue = r.QueueLengthChart as CartesianChart
            ?? throw new InvalidOperationException("QueueLengthChart must be a CartesianChart");
        Assert.Equal(3, queue.Series.Count());

        // 4. Waiting-time histogram (zero bar + readable positive bins + optional
        // overflow, first stage selected by default — Phase 8Z / D-224).
        Assert.True(r.HasWaitHistogramChart);
        Assert.NotNull(r.WaitHistogram);
        Assert.InRange(r.WaitHistogram!.Categories.Count, 1, 12);
        Assert.Equal(outcome.Result!.StageMetrics[0].PatientsServed, r.WaitHistogram.Counts.Sum());
        Assert.DoesNotContain("[", r.WaitHistogram.Categories);
        Assert.Equal(outcome.Result!.StageMetrics[0].StageName, r.SelectedWaitStage);

        // 5. Chi-square table: Inter-arrival + one row per stage (4 fits).
        Assert.Equal(4, r.ChiSquareRows.Count);

        // 6. Event trace is populated at State level.
        Assert.False(string.IsNullOrWhiteSpace(r.TraceText));

        // 7. Simulation verification (Phase 8B): one report card per series
        // (inter-arrival + 3 stages). With λ=0.5 every series clears the sample
        // threshold of the five-expected-per-bin chi-square test, so all four cards
        // carry drawable histograms.
        Assert.False(r.SimulationVerification.IsEmpty);
        Assert.Equal(4, r.SimulationVerification.Charts.Count);
        Assert.NotNull(r.SimulationVerification.Charts[0].ChartContent);

        // 8. Analytical validation (Phase 8C): this run is a single transient
        // clinic day (λ=0.1), far below the 100,000-minute steady-state
        // threshold, so the widget is present but carries its explanatory empty
        // state — M/M/c is a steady-state result and must not be compared
        // against a transient run (D-137). The populated-table case is covered
        // by Phase8CValidationTests, not here.
        Assert.True(r.AnalyticalValidation.IsEmpty);
        Assert.Empty(r.AnalyticalValidation.Rows);

        // And the FR-UI-14 contract: all seven toggleable widgets are visible
        // together. "trace" is absent by design since 8Q.4 (D-184) — the trace is
        // pinned at the bottom of the panel and is not a toggleable widget.
        Assert.Equal(new[] { "metrics", "chiSquare",
            "utilisation", "queueLength", "waitHistogram", "simulationVerification",
            "analyticalValidation" }, r.VisibleWidgets);
    }

    /// <summary>
    /// The widget stack scrolls (5c.1), so a tall window alone does not prove the
    /// capture shows everything — a widget below the results viewport would be
    /// clipped. The last toggleable widget is Analytical Validation, so if its card
    /// bottom fits inside the window, every widget above it does too.
    /// </summary>
    /// <remarks>
    /// Phase 8T.5 moved the event trace into the same sequence, AFTER the widgets.
    /// The trace is not a toggleable widget and is thousands of pixels tall, so
    /// measuring its bottom would fail every capture for a reason this frame is not
    /// about. The card that must fit the frame is the last WIDGET, and the trace is
    /// covered by its own frame (<c>phase-8t4-event-trace-table.png</c>).
    /// </remarks>
    private static void AssertAllWidgetsInsideOneFrame(Window window)
    {
        var panel = window.GetVisualDescendants().OfType<ResultsPanel>().Single();
        var lastWidget = panel.GetVisualDescendants().OfType<Border>()
            .Single(b => b.Name == "AnalyticalValidationWidget");
        Assert.True(
            lastWidget.IsEffectivelyVisible,
            "precondition: every widget must be visible for this frame");

        Point? bottom = lastWidget.TranslatePoint(new Point(0, lastWidget.Bounds.Height), window);
        Point mapped = bottom ?? throw new InvalidOperationException("the last widget must map into the window coordinate space");
        double cardBottom = mapped.Y;
        Assert.True(cardBottom <= window.ClientSize.Height + 1,
            $"the last widget ends at y={cardBottom:0} but the window client is only {window.ClientSize.Height:0} tall — the frame would clip it");
    }

    private static long Capture(Window window, string fileName)
    {
        var frame = HeadlessScreenshot.Capture(window);
        var shotDir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
        Directory.CreateDirectory(shotDir);
        var shotPath = Path.Combine(shotDir, fileName);
        frame.Save(shotPath);
        return new FileInfo(shotPath).Length;
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
            ?? throw new InvalidOperationException("could not locate OpdSimulator.sln from " + start);
    }

    private static string SamplePath(string fileName)
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir, "samples", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new FileNotFoundException($"Sample file {fileName} not found above {AppContext.BaseDirectory}");
    }
}