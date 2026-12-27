using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Stages;
using Serilog;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Stage busy-status chart and submission cleanup checks: per-stage busy lines,
/// stage filtering, and removal of closed-clinic dead time from both multi-day
/// charts (queue length and busy status).
/// </summary>
public class BusyStatusChartTests
{
    private static readonly ILogger NullLog = new LoggerConfiguration()
        .MinimumLevel.Warning()
        .CreateLogger();

    private static SimulationResult MultiDayResult() => new()
    {
        Sessions = new[]
        {
            new ClinicSession(1, 0, DayOfWeek.Saturday),
            new ClinicSession(2, 2, DayOfWeek.Monday),
        },
        SessionLengthMinutes = 165,
        StageMetrics = new[]
        {
            new StageMetrics
            {
                StageName = "Reception",
                ServerCount = 2,
                BusyServersSeries = new[]
                {
                    new BusySample(0, 0), new BusySample(30, 1), new BusySample(164, 2),
                    new BusySample(200, 0), new BusySample(2 * 1440 + 10, 1),
                },
            },
            new StageMetrics
            {
                StageName = "Screening",
                ServerCount = 1,
                BusyServersSeries = new[]
                {
                    new BusySample(5, 1), new BusySample(60, 0), new BusySample(2 * 1440 + 20, 1),
                },
            },
        },
    };

    [Fact]
    public void Build_MultiDay_CompressesClosedPeriodsAndInsertsSeams()
    {
        var data = BusyStatusChartService.Build(MultiDayResult());

        Assert.True(data.HasSeries);
        Assert.NotNull(data.TimeAxis);
        Assert.True(data.TimeAxis!.Compressed);
        Assert.Equal(2, data.TimeAxis.Segments.Count);
        // Session 1 width 200 (165 + 35 drain), then gutter 3, then session 2 165.
        Assert.Equal(368d, data.TimeAxis.Maximum);

        var reception = data.Series.Single(s => s.StageName == "Reception");
        Assert.Contains(reception.Points, p => !p.IsSeam && p.Time == 200 && p.BusyServers == 0);
        Assert.Contains(reception.Points, p => !p.IsSeam && p.Time == 213 && p.BusyServers == 1);
        Assert.Single(reception.Points, p => p.IsSeam);
        Assert.DoesNotContain(reception.Points, p => !p.IsSeam && p.Time > 1440);
    }

    [Fact]
    public void Build_StageFilter_ReturnsOnlyTheChosenStage()
    {
        var result = MultiDayResult();
        var all = BusyStatusChartService.Build(result);
        var only = BusyStatusChartService.Build(result, stageLabel: "Screening");

        Assert.Equal(2, all.Series.Count);
        Assert.Equal("Screening", Assert.Single(only.Series).StageName);
        Assert.Contains(BusyStatusChartService.AllStagesLabel,
            BusyStatusChartService.StageOptions(result));
    }

    [Fact]
    public void Builder_UsesOneStepLinePerStageWithDistinctStageColours()
    {
        var data = BusyStatusChartService.Build(MultiDayResult());
        var chart = ChartControlBuilder.BuildBusyStatusChart(data);

        Assert.NotNull(chart);
        var lines = chart!.Series
            .Select(s => Assert.IsType<StepLineSeries<ObservablePoint>>(s))
            .ToList();
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.Name == "Reception");
        Assert.Contains(lines, l => l.Name == "Screening");
        var colours = lines.Select(l => ((SolidColorPaint)l.Stroke!).Color).ToList();
        Assert.NotEqual(colours[0], colours[1]);
        Assert.NotNull(lines.Single(l => l.Name == "Reception").YToolTipLabelFormatter);
    }


    [Theory]
    [InlineData(180, "180")]
    [InlineData(125.5, "126")]
    [InlineData(1563.0667, "1563")]
    [InlineData(46264.0833, "46264")]
    public void ResultsPanel_OperatingTime_ShowsTotalMinutes(double minutes, string expected)
    {
        var panel = new ResultsPanelViewModel();
        var result = new SimulationResult { OperatingTimeMinutes = minutes };
        panel.CompleteRun(new RunOutcome(result, Array.Empty<FitReport>(), Array.Empty<string>(), 0.0, null));
        var row = Assert.Single(panel.SystemMetrics, r => r.Label.StartsWith("Operating time"));
        Assert.Equal("Operating time T (min)", row.Label);
        Assert.Equal(expected, row.Value);
        Assert.Equal(minutes, result.OperatingTimeMinutes);
    }
}
