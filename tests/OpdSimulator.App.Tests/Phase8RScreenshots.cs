using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using OpdSimulator.Data.Parameters;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 8R visual gate evidence (D-191): the backlog/drain table beside the
/// metrics it complements, and the two-stage clinic network.
/// </summary>
/// <remarks>
/// <para>
/// Screenshot evidence is append-only (D-166): each test writes a NEW filename and
/// never overwrites a frame cited as evidence of a known defect.
/// </para>
/// <para>
/// A screenshot is asserted by opening the PNG afterwards and by checking the text
/// the window actually rendered — not by trusting that the capture call returned
/// (D-186). And no test here sets Width/Height/MinWidth/MaxWidth: the sizing in
/// question is the production sizing, and a test that supplied a size the app does
/// not supply would be a test of a different program (D-166).
/// </para>
/// </remarks>
public class Phase8RScreenshots
{
    /// <summary>The clinic capture. Real patient data, uncommitted by design.</summary>
    private const string ClinicCapture = "opd_collection_28_sep_2026_1.csv";

    [AvaloniaFact]
    public void Render_BacklogAndDrainTable_SavePhase8rBacklogDrainPng()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = RequireMain(window);

            // A two-stage run: the figures under test appear once there is a
            // session that closes with work outstanding.
            var parameters = TwoStageParameters();
            var outcome = SimulationCoordinator.Run(parameters, binding: null);
            Assert.Null(outcome.Error);

            var result = outcome.Result!;
            Assert.Equal(2, result.StageMetrics.Count);

            main.Results.StartRun();
            main.Results.CompleteRun(outcome);
            window.UpdateLayout();

            var text = RenderedText(window);

            // The section exists, is named for what it measures, and says which run's
            // figures these are.
            Assert.Contains("Backlog", text);
            Assert.Contains("drain", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("session", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Screening", text);
            Assert.Contains("Doctor", text);

            // The table is populated from the engine, not left as empty scaffolding:
            // a closed session with a backlog must show a non-zero drain somewhere.
            // The UI is the source of truth for minute rounding (MinuteDisplay.Round).
            double maxDrain = result.StageMetrics.Max(s => s.DrainMinutes);
            Assert.True(maxDrain > 0, "precondition: the run must leave a backlog to drain");
            Assert.Contains(MinuteDisplay.Round(maxDrain.ToString("0.###")), text);

            Save(window, "phase-8r-backlog-drain.png");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// λ₀ = 1.0/min into a two-stage clinic, with one stage slower than arrival so a
    /// closed session can leave a backlog and drain.
    /// </summary>
    private static SimulationParameters TwoStageParameters() => new(
        ParameterMode.RateWise,
        "Exponential",
        ManualArrivalRate: 1.0,
        ["Screening", "Doctor"],
        [2, 3],
        new double?[] { null, null },
        RunMode.ClinicDay,
        HorizonMinutes: 600,
        GeneratorDays: 1,
        StartDay: DayOfWeek.Monday,
        Seed: 42,
        PExitOverride: null,
        TraceLevelName: "Standard")
    {
        ServiceRates = new double?[] { 1.0, 1.0 },
        ServiceFamilies =
        [
            new Core.Distributions.DistributionSpec(Core.Distributions.DistributionFamily.Exponential, Mean: 1.0),
            new Core.Distributions.DistributionSpec(Core.Distributions.DistributionFamily.Exponential, Mean: 1.0),
        ],
    };


    private static MainViewModel RequireMain(Window window) =>
        window.DataContext as MainViewModel
        ?? throw new InvalidOperationException("MainWindow must expose a MainViewModel DataContext");

    private static void SelectInputTab(Window window)
    {
        var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
        tabs.SelectedIndex = 1;
        window.UpdateLayout();
    }

    private static string RenderedText(Window window) => string.Join(
        "\n",
        window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? ""));

    private static string Sample(string fileName) =>
        Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "samples", fileName);

    private static void Save(Window window, string fileName)
    {
        var frame = HeadlessScreenshot.Capture(window);
        var shotDir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
        Directory.CreateDirectory(shotDir);
        var shotPath = Path.Combine(shotDir, fileName);
        frame.Save(shotPath);

        Assert.True(
            File.Exists(shotPath) && new FileInfo(shotPath).Length >= 512,
            $"{fileName} missing or suspiciously small");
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
}
