using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Stages;
using Serilog;
using Xunit;

namespace OpdSimulator.App.Tests;

public class CpTests
{
    [Fact]
    public void CutoffUsesFirstRoundedOne()
    {
        var cp = new PoissonLimit(2.89);
        Assert.Equal(18, cp.Count);
        Assert.Equal(Math.Exp(-2.89), cp.Rows[0].Probability, 12);
        Assert.Equal(.999999998, Math.Round(cp.Rows[17].Cumulative, 9));
        Assert.Equal(1, Math.Round(cp.Rows[18].Cumulative, 9));
        Assert.True(cp.Rows[18].Cumulative < 1);
        Assert.All(cp.Rows, row => Assert.InRange(row.Cumulative, 0, 1));
        Assert.True(new PoissonLimit(800).Count > 800);
        foreach (double invalid in new[] { -1, 0, double.NaN, double.PositiveInfinity, 1e-12, 10001 })
            Assert.ThrowsAny<ArgumentException>(() => new PoissonLimit(invalid));
    }

    [Fact]
    public void DrainAndSeedAreReproducible()
    {
        var network = new NetworkTopology(2.89, new[] {
            new StageSpec("Reception", 2, 3), new StageSpec("Screening", 2, 3),
            new StageSpec("Doctor", 3, 3) }, exitStageIndex: 1, exitProbability: .4);
        var engine = new Engine(new SeededRandomSource(), Log.Logger);
        var run = engine.RunCp(network, 42);
        Assert.Equal(18, run.TotalPatientsServed);
        Assert.Equal(18, run.Patients.Count);
        Assert.Equal(18, run.GeneratedInterArrivalSamples.Count);
        Assert.True(run.Patients[0].Arrival > 0);
        Assert.Equal(run.Patients.Max(p => p.Exit), run.OperatingTimeMinutes);
        Assert.Empty(run.Sessions);
        Assert.Equal(0, run.Cp!.Events.Last().Pending);
        Assert.Equal(18, run.Cp.Draws.Count(d => d.Purpose == "Arrival gap"));
        Assert.Equal(run.Intervals.Count, run.Cp.Draws.Count(d => d.Purpose == "Service"));
        Assert.All(run.Cp.Draws, draw => Assert.InRange(draw.Patient, 1, 18));
        Assert.Equal(0, run.NotAdmittedArrivals);
        Assert.InRange(run.StageMetrics[2].ObservedArrivals, 1, 17);
        double arrival = 0;
        foreach (var p in run.Patients)
        {
            arrival += run.GeneratedInterArrivalSamples[p.PatientId - 1];
            Assert.Equal(arrival, p.Arrival);
            Assert.NotNull(p.Exit);
        }
        var repeat = engine.RunCp(network, 42);
        Assert.Equal(run.Cp.Draws, repeat.Cp!.Draws);
        Assert.Equal(run.Intervals, repeat.Intervals);
        Assert.NotEqual(run.Patients[0].Arrival, engine.RunCp(network, 43).Patients[0].Arrival);
    }

    [Fact]
    public void ConfiguredConstantTimingsDrainFromLastArrival()
    {
        var spec = new DistributionSpec(DistributionFamily.Deterministic, .25);
        var network = new NetworkTopology(2, new[] { new StageSpec("Reception", 1, 4, spec) },
            arrivalDistribution: new DistributionSpec(DistributionFamily.Deterministic, .5));
        var result = new Engine(new SeededRandomSource(), Log.Logger).RunCp(network, 42);
        Assert.All(result.GeneratedInterArrivalSamples, gap => Assert.Equal(.5, gap));
        Assert.All(result.Intervals, s => Assert.Equal(.25, s.End - s.Start));
        Assert.Equal(.5 * result.Cp!.Count + .25, result.OperatingTimeMinutes);
    }

    [AvaloniaFact]
    public void FixedSeedRoundTripsAndResetRestoresAutomatic()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var config = ((MainViewModel)window.DataContext!).Config;
            config.CurrentSetupStep = 2;
            window.UpdateLayout();
            Assert.Null(config.EffectiveSeed);
            config.AdvancedIsOptionalEnabled = true;
            config.Seed.Value = "12345";
            var saved = PresetMapping.Capture(config);
            config.ResetToDefaults();
            Assert.Null(config.EffectiveSeed);
            PresetMapping.Apply(saved, config);
            Assert.Equal(12345, config.EffectiveSeed);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ManualCpUsesNoWindowOrFitAndExports()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = (MainViewModel)window.DataContext!;
            var config = main.Config;
            config.SourceMode = DataSourceMode.EnterManually;
            config.StageCount.Value = "1";
            config.ManualLambda.Value = "2.89";
            config.StageRows[0].MuValue = "4";
            Assert.False(config.IsAdvancedSectionExpanded);
            var parameters = config.TryBuildRunParameters()!;
            var outcome = SimulationCoordinator.Run(parameters, null);
            Assert.Null(outcome.Error);
            main.Results.CompleteRun(outcome, parameters);
            window.UpdateLayout();
            var controls = window.GetVisualDescendants().ToList();
            var totals = controls.OfType<TextBlock>().First(c => c.Text == "System totals");
            var journey = controls.OfType<Expander>().Single(e => e.Name == "JourneyExpander");
            Assert.True(controls.IndexOf(totals) < controls.IndexOf(journey));
            Assert.False(main.Results.ShowFitTable);
            Assert.Contains("Arrived 18", main.Results.PatientSummary);
            Assert.Contains("Completed 18", main.Results.PatientSummary);
            var details = main.Results.CpDetails!;
            Assert.Equal("1.000000000", details.Tables[0].Records.Last()[2]);
            Assert.Equal(18, details.Tables[1].Records.Count());
            Assert.Equal("0", details.Tables.Last().Records.Last().Last());
            using var stream = new MemoryStream();
            SimulationPdfReport.Write(stream, outcome.Result!, main.Results.CalculationsRows.ToArray(),
                ResultsPanelViewModel.BuildTraceRows(outcome.FullTraceEvents), true);
            Assert.True(stream.Length > 1000);
            if (Environment.GetEnvironmentVariable("OPD_CP_TEST_PDF") is { } file)
                File.WriteAllBytes(file, stream.ToArray());
            Assert.Null(parameters.Seed);
            var used = outcome.Result!.Seed;
            Assert.Contains(used.ToString(), main.Results.PatientSummary);
            Assert.NotEqual(used, SimulationCoordinator.Run(parameters, null).Result!.Seed);
            config.AdvancedIsOptionalEnabled = true;
            config.Seed.Value = "invalid";
            Assert.True(config.Seed.HasError);
            Assert.Null(config.TryBuildRunParameters());
            config.Seed.Value = used.ToString();
            Assert.False(config.Seed.HasError);
            var replay = SimulationCoordinator.Run(config.TryBuildRunParameters()!, null).Result!;
            Assert.Equal(outcome.Result.Cp!.Draws, replay.Cp!.Draws);
            Assert.Equal(outcome.Result.Intervals, replay.Intervals);
        }
        finally { window.Close(); }
    }
}
