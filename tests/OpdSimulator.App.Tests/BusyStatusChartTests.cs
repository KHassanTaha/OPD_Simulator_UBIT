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

    [Fact]
    public void ActualMultiDayRun_BothChartsRemoveClosedTimeDeadTime()
    {
        var topology = new NetworkTopology(
            arrivalRate: 0.5,
            new[]
            {
                new StageSpec("Screening", serverCount: 2, serviceRate: 1.0),
                new StageSpec("Doctor", serverCount: 3, serviceRate: 1.0),
            },
            exitStageIndex: 0,
            exitProbability: 0.5);
        var engine = new Engine(new SeededRandomSource(), NullLog);
        var result = engine.Run(topology, seed: 42,
            calendar: new ClinicCalendar(startDayOfWeek: DayOfWeek.Saturday),
            generatorDays: 3);

        var queue = QueueLengthChartService.Build(result, QueueLengthChartService.AllSessionsLabel);
        var busy = BusyStatusChartService.Build(result, QueueLengthChartService.AllSessionsLabel);

        Assert.NotNull(queue.TimeAxis);
        Assert.NotNull(busy.TimeAxis);
        Assert.Equal(3, queue.TimeAxis!.Segments.Count);
        Assert.Equal(queue.TimeAxis.Maximum, busy.TimeAxis!.Maximum);
        // Three 165-minute sessions plus gutters and short drains; the two
        // closed nights (2880 min) must not inflate the axis.
        Assert.True(queue.TimeAxis.Maximum < 1440,
            $"closed time leaked into the axis: {queue.TimeAxis.Maximum}");
        Assert.All(busy.Series, s =>
        {
            Assert.NotEmpty(s.Points);
            Assert.All(s.Points, p => Assert.InRange(p.BusyServers, 0, s.ServerCount));
            Assert.Contains(s.Points, p => p.BusyServers > 0);
        });
    }

    [Fact]
    public void ResultsPanel_OperatingTime_IsFormattedAsHoursMinutesSeconds()
    {
        var panel = new ResultsPanelViewModel();
        panel.CompleteRun(new RunOutcome(
            new SimulationResult { OperatingTimeMinutes = 125.5 },
            Array.Empty<FitReport>(),
            Array.Empty<string>(),
            0.0,
            null));

        var row = Assert.Single(panel.SystemMetrics, r => r.Label.StartsWith("Operating time"));
        Assert.Contains("HH:MM:SS", row.Label);
        Assert.Equal("02:05:30", row.Value);
    }

    [Fact]
    public void ResultsPanel_OperatingTime_HandlesDaysAndMonths()
    {
        var days = new ResultsPanelViewModel();
        days.CompleteRun(new RunOutcome(
            new SimulationResult { OperatingTimeMinutes = (24 * 3600 + 2 * 3600 + 3 * 60 + 4) / 60.0 },
            Array.Empty<FitReport>(),
            Array.Empty<string>(),
            0.0,
            null));

        var dayRow = Assert.Single(days.SystemMetrics, r => r.Label.StartsWith("Operating time"));
        Assert.Contains("DD:HH:MM:SS", dayRow.Label);
        Assert.Equal("01:02:03:04", dayRow.Value);

        var months = new ResultsPanelViewModel();
        months.CompleteRun(new RunOutcome(
            new SimulationResult
            {
                OperatingTimeMinutes = (32 * 24 * 3600 + 3 * 3600 + 4 * 60 + 5) / 60.0,
            },
            Array.Empty<FitReport>(),
            Array.Empty<string>(),
            0.0,
            null));

        var monthRow = Assert.Single(months.SystemMetrics, r => r.Label.StartsWith("Operating time"));
        Assert.Contains("MM:DD:HH:MM:SS", monthRow.Label);
        Assert.Equal("01:02:03:04:05", monthRow.Value);
    }
}
