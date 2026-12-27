using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Services;
using OpdSimulator.App.Views;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Queues;
using OpdSimulator.Core.Stages;
using Serilog;
using Xunit;
using SimulatorEngine = OpdSimulator.Core.Engine.Engine;

namespace OpdSimulator.App.Tests;

public sealed class PriorityReportTests
{
    [AvaloniaFact]
    public void PriorityConfigurationReachesCoordinatorAndResults()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = (MainViewModel)window.DataContext!;
            var config = main.Config;
            config.SourceMode = OpdSimulator.App.Models.DataSourceMode.EnterManually;
            config.StageCount.Value = "1";
            config.ManualLambda.Value = "0.2";
            config.StageRows[0].MuValue = "0.5";
            config.StageRows[0].Servers.Value = "2";
            config.PriorityEnabled = true;
            config.PriorityWeights = "0.3,0.7";
            config.StageRows[0].Discipline = QueueDiscipline.Preemptive;
            var parameters = config.TryBuildRunParameters()!;
            Assert.Equal(QueueDiscipline.Preemptive, parameters.StageDisciplines[0]);
            Assert.Equal(new[] { .3, .7 }, parameters.PriorityWeights);
            var outcome = SimulationCoordinator.Run(parameters, null);
            Assert.Null(outcome.Error);
            main.Results.CompleteRun(outcome, parameters);
            window.UpdateLayout();
            Assert.True(main.Results.HasPriorityResults);
            var gantt = window.GetVisualDescendants().OfType<Expander>()
                .Single(e => e.Name == "JourneyExpander");
            var journey = Assert.IsType<OpdSimulator.App.Controls.JourneyView>(gantt.Content);
            Assert.Null(journey.Content);
            gantt.IsExpanded = true;
            window.UpdateLayout();
            Assert.NotNull(journey.Content);
            gantt.IsExpanded = false;
            var serverPanel = window.GetVisualDescendants().OfType<Expander>().Single(e => e.Name == "ServerExpander");
            var servers = Assert.IsType<OpdSimulator.App.Controls.JourneyView>(serverPanel.Content);
            Assert.Null(servers.Content);
            serverPanel.IsExpanded = true;
            window.UpdateLayout();
            Assert.Contains(servers.GetVisualDescendants().OfType<TextBlock>(), b => b.Text == "1 · S1");
            serverPanel.IsExpanded = false;
            var dialog = new OpdSimulator.App.Controls.CalculationsDialog
            {
                Run = main.Results.ReportResult,
                Rows = main.Results.CalculationsRows
            };
            dialog.Show();
            try
            {
                dialog.UpdateLayout();
                var labels = dialog.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToArray();
                Assert.Contains("Patient records", labels);
                Assert.Contains("Total wait", labels);
                Assert.DoesNotContain("Team contributions", labels);
                Assert.DoesNotContain(labels, label => label?.Contains("Engine development", StringComparison.Ordinal) == true);
                Assert.Contains(labels, label => label?.StartsWith("Service Gantt") == true);
            }
            finally { dialog.Close(); }
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Priority analysis");
            using var frame = HeadlessScreenshot.Capture(window);
            var path = Path.Combine(AppContext.BaseDirectory, "priority-results.png");
            frame.Save(path);
            using var saved = new Avalonia.Media.Imaging.Bitmap(path);
            Assert.Equal(frame.PixelSize, saved.PixelSize);
            main.Results.Reset();
            Assert.False(main.Results.HasPriorityResults);
            Assert.False(main.Results.HasCalculations);
            Assert.Empty(main.Results.ReportTraceEvents);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void DownloadSampleReimportsWithExistingParser()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try
        {
            using (var sample = typeof(InputTab).Assembly.GetManifestResourceStream("OpdSimulator.App.SampleClinic.csv")!)
            using (var output = File.Create(path))
                sample.CopyTo(output);
            var binding = DataAnalyzer.Analyze(path);
            Assert.True(binding.IsUsable, binding.ErrorMessage ?? string.Join("; ", binding.Issues));
            Assert.Equal(3, binding.StageNames.Count);
            Assert.Contains("priority", binding.DataSet!.Columns);
            var config = new ConfigPanelViewModel { SourceMode = OpdSimulator.App.Models.DataSourceMode.EnterManually };
            config.StageCount.Value = "1";
            config.ManualLambda.Value = "0.2";
            config.StageRows[0].Servers.Value = "2";
            config.StageRows[0].MuValue = "0.5";
            var parameters = config.TryBuildRunParameters()! with { ImportPriorityWeights = true };
            var outcome = SimulationCoordinator.Run(parameters, binding);
            Assert.Null(outcome.Error);
            var expected = Enumerable.Range(1, 3).Select(level =>
                (double)binding.DataSet.Rows.Count(row => row["priority"] == level.ToString())).ToArray();
            Assert.Equal(expected, outcome.Result!.PriorityWeights);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void FullAppendixRetentionDoesNotTruncateAtTheUiLimit()
    {
        var sink = new CollectionTraceSink(OpdSimulator.Core.Trace.TraceLevel.Standard, capacity: 2, retainFullTrace: true);
        for (int i = 0; i < 5; i++)
            sink.Write(new OpdSimulator.Core.Trace.TraceEvent(i, OpdSimulator.Core.Trace.TraceEventType.Arrival,
                i + 1, "Screening", null, 1, null));
        Assert.Equal(2, sink.Events.Count);
        Assert.Equal(5, sink.FullEvents.Count);
        Assert.Equal(1, sink.FullEvents[0].PatientId);
    }

    [Fact]
    public void OversizedPresetPreservesCurrentConfiguration()
    {
        var config = new ConfigPanelViewModel();
        config.StageRows[0].StageName = "Original";
        var preset = new PresetConfig { StageCount = "4", Stages = Enumerable.Range(1, 4)
            .Select(index => new PresetStage { Name = "Stage " + index }).ToArray() };
        Assert.Throws<PresetException>(() => PresetMapping.Apply(preset, config));
        Assert.Equal("Original", config.StageRows[0].StageName);
        Assert.Equal(4, preset.Stages.Count);
    }

    [Fact]
    public void InvalidCsvPriorityReportsItsColumnAndRow()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");
        try
        {
            File.WriteAllText(path, "arrival_time,departure_stage,screening_start,screening_end,priority\n08:15,Screening,08:16,08:20,0\n");
            var binding = DataAnalyzer.Analyze(path);
            Assert.False(binding.IsUsable);
            Assert.Contains(binding.Issues, issue => issue.ColumnName == "priority" && issue.RowNumber == 1);
        }
        finally { File.Delete(path); }
    }

    [AvaloniaFact]
    public void PatientGanttMatchesTransfersAndPaginates()
    {
        var topology = new NetworkTopology(80, new[] {
            new StageSpec("Reception", 2, 100), new StageSpec("Screening", 1, 100),
            new StageSpec("Doctor", 1, 100) }, exitStageIndex: 1, exitProbability: .4);
        var sink = new CollectionTraceSink(OpdSimulator.Core.Trace.TraceLevel.Detailed, retainFullTrace: true);
        var result = new SimulatorEngine(new SeededRandomSource(), Log.Logger).RunCp(topology, 42, traceSink: sink);
        var chart = new JourneyChart(result);
        Assert.True(chart.Rows.Length > 100);
        var slow = new NetworkTopology(.05, new[] {
            new StageSpec("Reception", 2, 1), new StageSpec("Screening", 1, 1),
            new StageSpec("Doctor", 1, 1) });
        var slowRun = new SimulatorEngine(new SeededRandomSource(), Log.Logger).RunCp(slow, 42);
        var servers = new JourneyChart(slowRun, servers: true);
        Assert.True(servers.PageCount > 1);
        var pages = Enumerable.Range(0, servers.PageCount).Select(servers.Page).ToArray();
        Assert.All(pages, p => Assert.Equal(4, p.Rows.Length));
        foreach (var interval in slowRun.Intervals.Where(i => i.Server.HasValue))
        {
            var lane = pages.Single(p => p.Start <= interval.Start && interval.Start < p.Start + p.Scale)
                .Rows.Single(r => r.Label == $"{interval.Stage + 1} · S{interval.Server}");
            Assert.Contains(lane.Parts, part => part.Start == interval.Start && part.End == interval.End &&
                part.Name == $"P{interval.Patient}");
        }
        var trace = ResultsPanelViewModel.BuildTraceRows(sink.FullEvents);
        Assert.All(trace, r => { Assert.DoesNotContain(".", r.MinuteLabel); Assert.Equal(5, r.ClockLabel.Length); });
        Assert.Contains(trace, r => r.Type == "ROUTE" && r.Detail == "Reception → Screening");
        Assert.Contains(chart.Rows, r => r.Parts.Any(p => p.Name == "Screening") && !r.Parts.Any(p => p.Name == "Doctor"));
        foreach (var row in chart.Rows)
        {
            var events = sink.FullEvents.Where(e => e.PatientId == row.Patient.PatientId).ToList();
            foreach (var part in row.Parts.Where(p => p.Color != JourneyChart.Waiting))
            {
                int start = events.FindIndex(e => e.StageName == part.Name && e.Type == OpdSimulator.Core.Trace.TraceEventType.StartService && e.Time == part.Start);
                Assert.True(start >= 0);
                Assert.Contains(events, e => e.StageName == part.Name && e.Type == OpdSimulator.Core.Trace.TraceEventType.EndService && e.Time == part.End);
                if (part.Name != "Reception")
                    Assert.Contains(events.Take(start), e => e.StageName == part.Name && e.Type == OpdSimulator.Core.Trace.TraceEventType.Route);
            }
        }
        var view = new OpdSimulator.App.Controls.JourneyView { DataContext = result };
        var window = new Window { Content = view };
        window.Show();
        try
        {
            window.UpdateLayout();
            var next = view.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content, "Next"));
            Assert.True(next.IsEnabled);
            next.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), b => b.Text == "P21");
            using var frame = HeadlessScreenshot.Capture(window);
            frame.Save(Path.Combine(AppContext.BaseDirectory, "journey-page2.png"));
        }
        finally { window.Close(); }
        string path = Path.Combine(AppContext.BaseDirectory, "journey-report.pdf");
        using (var file = File.Create(path))
            SimulationPdfReport.Write(file, result, CalculationsTextBuilder.BuildRows(result, null, "Manual", null), trace, true);
        using var saved = File.OpenRead(path);
        Assert.True(saved.Length > 1000);
    }

    [Fact]
    public void ExportUsesActualPriorityRunAndCalculationRows()
    {
        var topology = new NetworkTopology(.3, new[]
        {
            new StageSpec("Reception", 1, .6) { Discipline = QueueDiscipline.NonPreemptive },
            new StageSpec("Screening", 1, .5) { Discipline = QueueDiscipline.Preemptive },
            new StageSpec("Doctor", 1, .4) { Discipline = QueueDiscipline.Preemptive }
        }, exitStageIndex: 1, exitProbability: .4) { PriorityWeights = new[] { .2, .3, .5 } };
        var sink = new CollectionTraceSink(OpdSimulator.Core.Trace.TraceLevel.Detailed, retainFullTrace: true);
        var result = new SimulatorEngine(new SeededRandomSource(), Log.Logger).RunCp(topology, 42, traceSink: sink);
        var rows = CalculationsTextBuilder.BuildRows(result, null, "Manual", null);
        Assert.Contains(rows, row => row.Label.Contains("Priority 1"));
        var visuals = new RunVisuals(result);
        Assert.Equal(1d, visuals.Charts().Single(chart => chart.Percent).Scale);
        var records = visuals.Patients().ToArray();
        Assert.Equal(result.Patients.Count, records.Length);
        foreach (var (patient, record) in result.Patients.Zip(records))
        {
            var intervals = result.Intervals.Where(i => i.Patient == patient.PatientId).ToArray();
            Assert.Equal(patient.Wait, intervals.Where(i => i.Server.HasValue).Sum(i => i.Start - i.Entered), 8);
            Assert.All(intervals, i => Assert.True(i.End >= i.Start && i.Start >= i.Entered));
            for (int stage = 0; stage < 3; stage++)
                Assert.Equal(!intervals.Any(i => i.Stage == stage), record[6 + stage] == "N/A");
            if (patient.Exit.HasValue)
                Assert.Equal(patient.Wait.ToString("F3"), record[^1]);
        }
        Assert.Equal(result.Patients.Count, result.PriorityStatistics.Sum(priority => priority.Arrivals));
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");
        try
        {
            using (var stream = File.Create(path))
                SimulationPdfReport.Write(stream, result, rows, ResultsPanelViewModel.BuildTraceRows(sink.FullEvents), true);
            byte[] data = File.ReadAllBytes(path);
            Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(data, 0, 5));
            Assert.True(data.Length > 1000);
            File.Copy(path, Path.Combine(AppContext.BaseDirectory, "priority-simulation-report.pdf"), true);
        }
        finally { File.Delete(path); }
    }
}
