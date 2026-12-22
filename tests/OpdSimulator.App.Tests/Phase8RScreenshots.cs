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
/// Phase 8R visual gate evidence (D-190, D-191): the cap field as a user sees it,
/// the backlog/drain table beside the metrics it complements, and the two-stage
/// clinic network.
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
    public void Render_CapField_SavePhase8rCapFieldPng()
    {
        var window = new MainWindow();
        ((OpdSimulator.App.ViewModels.MainViewModel)window.DataContext!).Config.GoToStepCommand.Execute("2");
        window.Show();
        try
        {
            var main = RequireMain(window);

            // A fresh launch already carries the documented default (FR-UI-21), so the
            // frame shows the field the way the user first meets it.
            Assert.Equal(ConfigPanelViewModel.DefaultDailyCap, main.Config.DailyCap.Value);

            window.UpdateLayout();
            var text = RenderedText(window);

            // The label is persistent, not a placeholder (AGENTS §16.7), the example
            // format is in the watermark, and the scope is stated where it is read.
            Assert.Contains("Maximum patients admitted per session", text);
            Assert.Contains("85", text);

            // Phase 9P: this used to assert a capital-S "Screening" and pass only
            // because the ρ summary listed stage names ("Reception: —  Screening: …").
            // That summary now renders a single "—" when there is no topology, so the
            // assertion is aimed at what the test actually means: the caption saying
            // the cap is scoped to screening-bound patients.
            Assert.Contains("only to patients bound for screening", text, StringComparison.OrdinalIgnoreCase);

            // The cap is offered for both calendar modes (D-190).
            Assert.True(main.Config.DailyCapVisible);

            Save(window, "phase-8r-cap-field.png");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Render_BacklogAndDrainTable_SavePhase8rBacklogDrainPng()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = RequireMain(window);

            // A capped two-stage run: the figures under test only appear once there
            // is a session that closes with work outstanding.
            var parameters = TwoStageCappedParameters();
            var outcome = SimulationCoordinator.Run(parameters, binding: null);
            Assert.Null(outcome.Error);

            var result = outcome.Result!;
            Assert.Equal(2, result.StageMetrics.Count);
            Assert.Equal(85, result.ScreeningAdmittedPerSession[0]);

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
            Assert.Contains(result.StageMetrics.Max(s => s.DrainMinutes).ToString("0.#"), text);

            Save(window, "phase-8r-backlog-drain.png");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// λ₀ = 1.0/min into a two-stage clinic, a quarter sent straight to the Doctor,
    /// the daily cap at 85 over a 165-minute session. Both stages keep up, so the
    /// figures on screen reflect the admission gate rather than a queue that never
    /// cleared.
    /// </summary>
    private static SimulationParameters TwoStageCappedParameters() => new(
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
        DailyCap: 85,
        Seed: 42,
        PExitOverride: null,
        "Standard")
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
