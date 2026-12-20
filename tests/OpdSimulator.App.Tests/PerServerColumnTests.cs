using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// FR-DATA-10 (D-273): optional per-stage server-ID columns. When present,
/// historical per-server utilisation is computed and its imbalance flagged;
/// when absent, files still load and historical validation falls back to
/// stage-level figures.
/// </summary>
public class PerServerColumnTests
{
    [Fact]
    public void PerServerColumns_Present_ComputeEachServerFromItsOwnBusyMinutes()
    {
        // Four screening visits. With no session_date column the file is one
        // operating session (165 min, D-172). S1 serves one 10-minute visit; S2
        // serves 10 + 10 + 20 = 40 minutes.
        //   S1 per-server = 10 ÷ 165 = 6.06%
        //   S2 per-server = 40 ÷ 165 = 24.24%  (range 18.18 pp > 15 pp)
        //   stage-level   = 50 ÷ (2 × 165) = 15.15%
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,screening_server\n"
            + "08:00,Screening,08:05,08:15,S1\n"
            + "08:10,Screening,08:16,08:26,S2\n"
            + "08:20,Screening,08:27,08:37,S2\n"
            + "08:30,Screening,08:38,08:58,S2\n";

        var binding = AnalyzeCsv(csv);

        // Missing server columns never matter, but these columns are present and
        // must not cause rejection either.
        Assert.True(binding.IsUsable);
        Assert.Empty(binding.Issues);
        Assert.Contains("screening_server", binding.DataSet!.Columns);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);
        tab.ServerCounts.Single(r => r.StageName == "Screening").Servers = "2";

        var stage = Assert.Single(tab.HistoricalMetrics.Stages);
        const double operating = 165.0;

        Assert.True(stage.HasPerServer);
        Assert.Equal(2, stage.PerServer.Count);
        Assert.Equal(new[] { "S1", "S2" }, stage.PerServer.Select(s => s.ServerId).ToArray());

        var s1 = stage.PerServer[0];
        var s2 = stage.PerServer[1];
        Assert.Equal(10.0, s1.BusyMinutes, 9);
        Assert.Equal(40.0, s2.BusyMinutes, 9);
        Assert.Equal(10.0 / operating, s1.Utilisation, 9);
        Assert.Equal(40.0 / operating, s2.Utilisation, 9);

        // Stage-level is still the recorded-count formula, not redefined by IDs.
        Assert.Equal(50.0 / (2 * operating), stage.Utilisation, 9);

        // The displayed row prints the division that produced each percentage.
        Assert.Contains("10.0", s1.DivisionText);
        Assert.Contains(operating.ToString("F1", CultureInfo.InvariantCulture), s1.DivisionText);
        Assert.Contains("÷", s1.DivisionText);

        // Range 10 ÷ 58 = 17.24 pp exceeds 15 pp → imbalance flagged with cause.
        Assert.True(stage.HasImbalance);
        Assert.Contains("S2", stage.ImbalanceWarning);
        Assert.Contains("S1", stage.ImbalanceWarning);
        Assert.Contains("15.0 pp", stage.ImbalanceWarning);
        Assert.Contains("imbalanced", stage.ImbalanceWarning);

        // UI note now says the figures came from the file's server-ID columns.
        Assert.Contains("server-ID columns", tab.HistoricalMetrics.PerServerNote);
        Assert.Contains("busy minutes", tab.HistoricalMetrics.PerServerNote);
    }

    [Fact]
    public void PerServerColumns_Missing_LoadsCleanlyAndFallsBackToStageLevelOnly()
    {
        string path = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "samples", "sample_3stage_clinic.csv");
        var binding = Services.DataAnalyzer.Analyze(path);

        // The optional columns are absent — this must not be an issue.
        Assert.True(binding.IsUsable);
        Assert.DoesNotContain(binding.Issues, i =>
            (i.ColumnName ?? "").Contains("_server", StringComparison.OrdinalIgnoreCase));

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);

        Assert.NotEmpty(tab.HistoricalMetrics.Stages);
        foreach (var stage in tab.HistoricalMetrics.Stages)
        {
            Assert.False(stage.HasPerServer);
            Assert.Empty(stage.PerServer);
            Assert.False(stage.HasImbalance);
            Assert.Equal("", stage.ImbalanceWarning);
        }

        Assert.Contains("server-ID columns are not present", tab.HistoricalMetrics.PerServerNote);
    }

    [Fact]
    public void PerServerColumns_BlankServerCell_IsExcludedWithWarningButFileStaysValid()
    {
        // Three 10-minute screening rows; the middle row has no server ID.
        // No session_date column → the single-session 165-minute window. Stage
        // busy still counts all 30 minutes, but per-server busy uses only the
        // two identified rows (10 ÷ 165 each).
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,screening_server\n"
            + "08:00,Screening,08:00,08:10,A\n"
            + "08:12,Screening,08:12,08:22,\n"
            + "08:25,Screening,08:30,08:40,B\n";

        var binding = AnalyzeCsv(csv);

        Assert.True(binding.IsUsable);
        Assert.Empty(binding.Issues);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);
        tab.ServerCounts.Single(r => r.StageName == "Screening").Servers = "2";

        var stage = Assert.Single(tab.HistoricalMetrics.Stages);
        const double operating = 165.0;

        Assert.Equal(30.0, stage.TotalServiceMinutes, 9);
        Assert.Equal(2, stage.PerServer.Count);
        Assert.Equal(10.0 / operating, stage.PerServer[0].Utilisation, 9);
        Assert.Equal(10.0 / operating, stage.PerServer[1].Utilisation, 9);

        Assert.True(stage.HasPerServerWarning);
        Assert.Contains("1 row(s)", stage.PerServerWarning);
        Assert.Contains("no server ID", stage.PerServerWarning);
        Assert.Contains("excluded from per-server", stage.PerServerWarning);
    }

    [Fact]
    public void PerServerColumns_ImbalanceThreshold_IsStrictlyGreaterThanFifteenPoints()
    {
        Assert.Equal(0.15, HistoricalMetricsService.ImbalanceThreshold, 12);

        static HistoricalStageMetrics WithRange(double second)
        {
            var metric = new HistoricalStageMetrics("Screening", 2, 35, 100, 0.175)
            {
                PerServer = new[]
                {
                    new HistoricalServerMetrics("A", 10, 0.10),
                    new HistoricalServerMetrics("B", second * 100, second),
                },
            };
            return metric;
        }

        // 0.25 − 0.10 is exactly 0.15 in binary here. Exactly 0.15 is NOT
        // "greater than 0.15" (FR-STAT-7 strict boundary).
        var atBoundary = WithRange(0.25);
        Assert.Equal(0.15, atBoundary.ServerUtilisationRange, 12);
        Assert.False(atBoundary.HasImbalance);
        Assert.Equal("", atBoundary.ImbalanceWarning);

        var above = WithRange(0.26);
        Assert.True(above.ServerUtilisationRange > 0.15);
        Assert.True(above.HasImbalance);
        Assert.Contains("B", above.ImbalanceWarning);
        Assert.Contains("A", above.ImbalanceWarning);

        // One server cannot be imbalanced against itself.
        var single = new HistoricalStageMetrics("Screening", 1, 40, 100, 0.40)
        {
            PerServer = new[] { new HistoricalServerMetrics("A", 40, 0.40) },
        };
        Assert.False(single.HasImbalance);
    }

    [Fact]
    public void PerServerColumns_CaseAndWhitespaceVariants_AreOneServer()
    {
        // S1 and " s1 " are the same identity; trimmed, case-insensitive grouping
        // keeps the first spelling as the label and sums both rows.
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,screening_server\n"
            + "08:00,Screening,08:00,08:10,S1\n"
            + "08:10,Screening,08:10,08:20, s1 \n"
            + "08:20,Screening,08:20,08:30,S2\n";

        var binding = AnalyzeCsv(csv);
        Assert.True(binding.IsUsable);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);
        var stage = Assert.Single(tab.HistoricalMetrics.Stages);

        Assert.Equal(new[] { "S1", "S2" }, stage.PerServer.Select(s => s.ServerId).ToArray());
        Assert.Equal(20.0, stage.PerServer[0].BusyMinutes, 9);
        Assert.Equal(10.0, stage.PerServer[1].BusyMinutes, 9);
    }

    [Fact]
    public void PerServerColumns_PartialColumns_FallBackPerStage()
    {
        // screening_server present, doctor_server absent: Screening gets per-server
        // figures, Doctor falls back to stage-level only.
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,doctor_start,doctor_end,screening_server\n"
            + "08:00,Doctor,08:00,08:10,08:12,08:22,T1\n"
            + "08:20,Doctor,08:20,08:30,08:32,08:42,T2\n";

        var binding = AnalyzeCsv(csv);
        Assert.True(binding.IsUsable);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);

        var screening = tab.HistoricalMetrics.Stages.Single(r => r.StageName == "Screening");
        var doctor = tab.HistoricalMetrics.Stages.Single(r => r.StageName == "Doctor");

        Assert.True(screening.HasPerServer);
        Assert.Equal(2, screening.PerServer.Count);
        Assert.False(doctor.HasPerServer);
        Assert.Empty(doctor.PerServer);
        Assert.Contains("Stages without a server-ID column", tab.HistoricalMetrics.PerServerNote);
    }

    [Fact]
    public void PerServerColumns_UnservedStageRow_IsIgnoredRatherThanCountedAsBlank()
    {
        // A Screening exit never reaches Doctor, so its blank doctor_server cell is
        // expected and must not be reported as an excluded served row.
        string csv =
            "arrival_time,departure_stage,reception_start,reception_end,screening_start,screening_end,doctor_start,doctor_end,doctor_server\n"
            + "08:00,Screening,08:00,08:05,08:05,08:15,,,\n"
            + "08:20,Doctor,08:20,08:25,08:25,08:35,08:36,08:46,D1\n";

        var binding = AnalyzeCsv(csv);
        Assert.True(binding.IsUsable);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);

        var doctor = tab.HistoricalMetrics.Stages.Single(r => r.StageName == "Doctor");
        Assert.True(doctor.HasPerServer);
        var only = Assert.Single(doctor.PerServer);
        Assert.Equal("D1", only.ServerId);
        Assert.Equal(10.0, only.BusyMinutes, 9);
        Assert.False(doctor.HasPerServerWarning);
        Assert.Equal("", doctor.PerServerWarning);
    }

    [Fact]
    public void PerServerColumns_PresentButAllServedCellsBlank_KeepsStageLevelAndSaysColumnExists()
    {
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,screening_server\n"
            + "08:00,Screening,08:00,08:10,\n"
            + "08:20,Screening,08:20,08:30,\n";

        var binding = AnalyzeCsv(csv);
        Assert.True(binding.IsUsable);
        Assert.Empty(binding.Issues);

        var tab = new InputTabViewModel();
        tab.SetLoadedFile(binding);
        tab.ServerCounts.Single(r => r.StageName == "Screening").Servers = "2";

        var stage = Assert.Single(tab.HistoricalMetrics.Stages);
        Assert.True(stage.HasServerColumn);
        Assert.False(stage.HasPerServer);
        Assert.Empty(stage.PerServer);
        Assert.Equal(20.0, stage.TotalServiceMinutes, 9);
        Assert.Equal(20.0 / (2 * 165.0), stage.Utilisation, 9);
        Assert.StartsWith("2 row(s)", stage.PerServerWarning);
        Assert.Contains("Server-ID columns are present", tab.HistoricalMetrics.PerServerNote);
        Assert.DoesNotContain("server-ID columns are not present", tab.HistoricalMetrics.PerServerNote);
    }

    [AvaloniaFact]
    public void PerServerColumns_WindowWalkthrough_ShowsPerServerRowsAndImbalance()
    {
        string csv =
            "arrival_time,departure_stage,screening_start,screening_end,screening_server\n"
            + "08:00,Screening,08:05,08:15,S1\n"
            + "08:10,Screening,08:16,08:26,S2\n"
            + "08:20,Screening,08:27,08:37,S2\n"
            + "08:30,Screening,08:38,08:58,S2\n";

        string dir = Path.Combine(Path.GetTempPath(), "opd-per-server-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "per_server.csv");
        File.WriteAllText(path, csv);
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = window.DataContext as MainViewModel
                ?? throw new InvalidOperationException("MainWindow must expose MainViewModel");
            main.Config.ApplyLoadedFile(path);

            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
            tabs.SelectedIndex = 1;
            window.UpdateLayout();

            var screeningCount = main.InputTab.ServerCounts.Single(r => r.StageName == "Screening");
            screeningCount.Servers = "2";
            window.UpdateLayout();

            var stage = main.InputTab.HistoricalMetrics.Stages.Single(r => r.StageName == "Screening");
            Assert.True(stage.HasPerServer);
            Assert.True(stage.HasImbalance);

            // Scroll the per-server block into the viewport so the saved frame is
            // evidence of what the user sees when they inspect the split (D-169).
            var heading = window.GetVisualDescendants()
                .OfType<TextBlock>()
                .FirstOrDefault(t => (t.Text ?? "").StartsWith("Per server", StringComparison.Ordinal))
                ?? throw new InvalidOperationException("per-server heading was not realised");
            var scroller = heading.GetVisualAncestors().OfType<ScrollViewer>().First();
            var contentPosition = heading.TranslatePoint(new Point(0, 0), scroller);
            Assert.NotNull(contentPosition);
            scroller.Offset = new Vector(0, Math.Max(0, contentPosition!.Value.Y - 12));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var text = string.Join("\n", window.GetVisualDescendants()
                .OfType<TextBlock>()
                .Select(t => t.Text ?? ""));

            Assert.Contains("Per server", text);
            Assert.Contains("S1", text);
            Assert.Contains("S2", text);
            Assert.Contains("imbalanced", text);
            Assert.Contains("S1", stage.ImbalanceWarning);
            Assert.Contains("S2", stage.ImbalanceWarning);

            var shotDir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
            Directory.CreateDirectory(shotDir);
            var shotPath = Path.Combine(shotDir, "fr-data-10-per-server-utilisation.png");
            HeadlessScreenshot.Capture(window).Save(shotPath);
            Assert.True(File.Exists(shotPath) && new FileInfo(shotPath).Length >= 512);
        }
        finally
        {
            window.Close();
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                // Best-effort temp cleanup; the test result does not depend on it.
            }
        }
    }

    private static DataBindingResult AnalyzeCsv(string csv)
    {
        string dir = Path.Combine(Path.GetTempPath(), "opd-per-server-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "per_server.csv");
        try
        {
            File.WriteAllText(path, csv);
            return Services.DataAnalyzer.Analyze(path);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                // Best-effort temp cleanup; the test result does not depend on it.
            }
        }
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
            dir = dir.Parent;

        return dir?.FullName
            ?? throw new InvalidOperationException("could not locate OpdSimulator.sln from " + start);
    }
}
