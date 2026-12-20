using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using OpdSimulator.Core.Engine;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// FR-UI-22 results-side contract: the chosen time unit must appear in every
/// results-panel caption that displays a rate, and the rate values beside
/// those captions must be expressed in that same unit. The engine and the
/// result record stay per-minute; only the presentation converts.
/// </summary>
public class ResultsUnitCaptionTests
{
    private static SimulationResult OneStageResult() => new()
    {
        TotalPatientsServed = 100,
        AverageWaitMinutes = 0.25,
        AverageQueueLength = 1.5,
        AverageSystemTimeMinutes = 2.5,
        ThroughputPerMinute = 0.5,
        OperatingTimeMinutes = 165,
        StageMetrics = new[]
        {
            new StageMetrics
            {
                StageName = "Doctor",
                ServerCount = 1,
                ArrivalRate = 0.2,
                ServiceRate = 0.4,
                Rho = 0.5,
                PatientsServed = 100,
                AverageWaitMinutes = 0.25,
                AverageQueueLength = 0.125,
                StageUtilisation = 0.5,
            },
        },
    };

    private static ResultsPanelViewModel CompletedResults()
    {
        var results = new ResultsPanelViewModel();
        results.CompleteRun(new RunOutcome(
            OneStageResult(),
            Array.Empty<Models.FitReport>(),
            Array.Empty<string>(),
            0.2,
            0.0,
            null));
        return results;
    }

    [Fact]
    public void ResultsPanel_DefaultsToMinutes_RateCaptionsAndValuesArePerMinute()
    {
        var results = CompletedResults();

        Assert.Equal(TimeUnit.Minutes, results.TimeUnit);
        Assert.Equal("Rates (λ, μ) per min", results.StageRatesCaption);
        var throughput = Assert.Single(results.SystemMetrics, m => m.Label.StartsWith("Throughput", StringComparison.Ordinal));
        Assert.Equal("Throughput (per min)", throughput.Label);
        Assert.Equal("0.5", throughput.Value);
        Assert.Equal("0.2", results.StageRows[0].ArrivalRate);
        Assert.Equal("0.4", results.StageRows[0].ServiceRate);
        // Durations are not rates and stay in the project's native minutes.
        Assert.Contains(results.SystemMetrics, m => m.Label == "Average wait (min)");
    }

    [Fact]
    public void ResultsPanel_UnitChangeAfterRun_ConvertsRatesAndUpdatesCaptions()
    {
        var results = CompletedResults();

        results.TimeUnit = TimeUnit.Seconds;

        Assert.Equal("Rates (λ, μ) per s", results.StageRatesCaption);
        var secondsThroughput = Assert.Single(results.SystemMetrics, m => m.Label.StartsWith("Throughput", StringComparison.Ordinal));
        Assert.Equal("Throughput (per s)", secondsThroughput.Label);
        Assert.Equal("0.008", secondsThroughput.Value);
        Assert.Equal("0.003", results.StageRows[0].ArrivalRate);
        Assert.Equal("0.007", results.StageRows[0].ServiceRate);

        results.TimeUnit = TimeUnit.Hours;

        Assert.Equal("Rates (λ, μ) per hour", results.StageRatesCaption);
        var hoursThroughput = Assert.Single(results.SystemMetrics, m => m.Label.StartsWith("Throughput", StringComparison.Ordinal));
        Assert.Equal("Throughput (per hour)", hoursThroughput.Label);
        Assert.Equal("30", hoursThroughput.Value);
        Assert.Equal("12", results.StageRows[0].ArrivalRate);
        Assert.Equal("24", results.StageRows[0].ServiceRate);

        // Switching back must reproduce the original presentation exactly.
        results.TimeUnit = TimeUnit.Minutes;
        Assert.Equal("Rates (λ, μ) per min", results.StageRatesCaption);
        var minutesThroughput = Assert.Single(results.SystemMetrics, m => m.Label.StartsWith("Throughput", StringComparison.Ordinal));
        Assert.Equal("Throughput (per min)", minutesThroughput.Label);
        Assert.Equal("0.5", minutesThroughput.Value);
        Assert.Equal("0.2", results.StageRows[0].ArrivalRate);
        Assert.Equal("0.4", results.StageRows[0].ServiceRate);
    }

    [Fact]
    public void ResultsPanel_UnitSetBeforeRun_IsUsedByTheFirstCompletedRun()
    {
        var results = new ResultsPanelViewModel { TimeUnit = TimeUnit.Hours };
        results.CompleteRun(new RunOutcome(
            OneStageResult(),
            Array.Empty<Models.FitReport>(),
            Array.Empty<string>(),
            0.2,
            0.0,
            null));

        Assert.Contains(results.SystemMetrics, m => m.Label == "Throughput (per hour)" && m.Value == "30");
        Assert.Equal("12", results.StageRows[0].ArrivalRate);
        Assert.Equal("24", results.StageRows[0].ServiceRate);
    }

    [Fact]
    public void MainViewModel_TimeUnitChange_PropagatesToResultsPanel()
    {
        var main = new MainViewModel(new ConfigPanelViewModel());

        main.Config.TimeUnit = TimeUnit.Seconds;

        Assert.Equal(TimeUnit.Seconds, main.Results.TimeUnit);
    }

    /// <summary>
    /// AGENTS §18 headless walkthrough on the production shell: change the one
    /// Time Unit selector state to Seconds, complete a run, and observe the
    /// results-panel throughput label, per-stage column values and rate caption
    /// rendered in seconds. Writes the append-only evidence frame
    /// <c>logs/screenshots/fr-ui-22-unit-captions.png</c>.
    /// </summary>
    [AvaloniaFact]
    public void ResultsUnitCaptions_HeadlessWalkthrough_RendersChosenUnit()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = (MainViewModel)window.DataContext!;
            main.Config.TimeUnit = TimeUnit.Seconds;
            main.Results.CompleteRun(new RunOutcome(
                OneStageResult(),
                Array.Empty<Models.FitReport>(),
                Array.Empty<string>(),
                0.2,
                0.0,
                null));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var texts = window.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible)
                .Select(t => t.Text)
                .ToList();

            Assert.Contains("Throughput (per s)", texts);
            Assert.Contains("Rates (λ, μ) per s", texts);
            Assert.DoesNotContain("Throughput (per min)", texts);
            Assert.DoesNotContain("Rates (λ, μ) per min", texts);

            var frame = HeadlessScreenshot.Capture(window);
            Save(frame, "fr-ui-22-unit-captions.png");
        }
        finally
        {
            window.Close();
        }
    }

    private static void Save(Avalonia.Media.Imaging.WriteableBitmap frame, string fileName)
    {
        var dir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName);
        frame.Save(path);
        Assert.True(File.Exists(path) && new FileInfo(path).Length >= 512,
            $"{fileName} missing or suspiciously small");
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
