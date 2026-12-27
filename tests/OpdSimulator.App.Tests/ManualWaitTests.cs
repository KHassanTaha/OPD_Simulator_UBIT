using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Queues;
using Xunit;

namespace OpdSimulator.App.Tests;

public class ManualWaitTests
{
    [Theory]
    [InlineData(TimeUnit.Minutes, 180, 2.02455717377233)]
    [InlineData(TimeUnit.Hours, 15, 10.6779093249585)]
    public void RateUnitsAndSeedReplay(TimeUnit unit, int patients, double duration)
    {
        var config = new ConfigPanelViewModel
        {
            SourceMode = DataSourceMode.EnterManually, TimeUnit = unit, AdvancedIsOptionalEnabled = true
        };
        config.ManualLambda.Value = "110";
        config.Seed.Value = "217490046";
        config.StageRows[1].Servers.Value = "2";
        string[] rates = { "120", "75", "85" };
        for (int i = 0; i < rates.Length; i++) config.StageRows[i].MuValue = rates[i];
        var parameters = config.TryBuildRunParameters()!;
        var run = SimulationCoordinator.Run(parameters, null).Result!;
        Assert.Equal(patients, run.TotalPatientsServed);
        Assert.Equal(duration, run.OperatingTimeMinutes, 9);
        Assert.Equal(run.Patients.Max(p => p.Exit!.Value), run.OperatingTimeMinutes);
        Assert.Equal(run.AverageWaitMinutes * run.ThroughputPerMinute, run.AverageQueueLength, 9);
        Assert.Equal(217490046, run.Seed);
        config.Seed.Value = "";
        var automatic = SimulationCoordinator.Run(config.TryBuildRunParameters()!, null).Result!;
        Assert.InRange(automatic.Seed, 100000, 999999);
        Assert.Equal(patients, automatic.TotalPatientsServed);
    }

    [Fact]
    public void CheckPatientWaitAgainstServiceIntervals()
    {
        var lines = new List<string> { "Unit,Servers,Priority,Discipline,Completed,Waited,MeanWaitMin,MaxWaitMin" };
        var folder = Environment.GetEnvironmentVariable("OPD_MANUAL_CHECK");
        foreach (var unit in new[] { TimeUnit.Minutes, TimeUnit.Seconds, TimeUnit.Hours })
        foreach (int servers in Enumerable.Range(1, 5))
        foreach (var rule in new QueueDiscipline?[] { null, QueueDiscipline.Fifo, QueueDiscipline.NonPreemptive, QueueDiscipline.Preemptive })
        {
            var config = new ConfigPanelViewModel
            {
                SourceMode = DataSourceMode.EnterManually, TimeUnit = unit,
                AdvancedIsOptionalEnabled = true, PriorityEnabled = rule.HasValue,
                PriorityWeights = "0.2,0.3,0.5"
            };
            config.StageCount.Value = "1";
            config.Seed.Value = "42";
            config.ManualLambda.Value = "4.5";
            var row = config.StageRows[0];
            row.Servers.Value = servers.ToString();
            row.MuValue = "9.2";
            row.Discipline = rule ?? QueueDiscipline.Fifo;
            var parameters = config.TryBuildRunParameters()!;
            var outcome = SimulationCoordinator.Run(parameters, null);
            Assert.Null(outcome.Error);
            var run = outcome.Result!;
            Assert.Equal(42, run.Seed);
            Assert.Equal(run.Cp!.Count, run.Patients.Count);
            Assert.Equal(run.Patients.Count, run.TotalPatientsServed);
            Assert.Equal(4.5 / (servers * 9.2), run.StageMetrics[0].Rho, 9);
            var service = run.Intervals.ToLookup(i => i.Patient);
            foreach (var p in run.Patients)
            {
                double busy = service[p.PatientId].Sum(i => i.End - i.Start);
                Assert.Equal(p.Exit!.Value - p.Arrival - busy, p.Wait, 9);
            }
            Assert.Equal(run.Patients.Average(p => p.Wait), run.AverageWaitMinutes, 9);
            if (rule.HasValue)
                Assert.Equal(run.AverageWaitMinutes, run.PriorityStatistics.Sum(s => s.AverageWait * s.Completed) / run.Patients.Count, 9);
            lines.Add(FormattableString.Invariant($"{unit},{servers},{rule.HasValue},{row.Discipline},{run.TotalPatientsServed},{run.Patients.Count(p => p.Wait > 1e-10)},{run.AverageWaitMinutes:F8},{run.Patients.Max(p => p.Wait):F8}"));
            if (unit == TimeUnit.Minutes && servers == 1 && rule == QueueDiscipline.Preemptive)
            {
                Assert.True(run.AverageWaitMinutes > 0);
                if (folder != null)
                foreach (var full in new[] { true, false })
                {
                    using var stream = File.Create(Path.Combine(folder, $"wait-{full}.pdf"));
                    SimulationPdfReport.Write(stream, run, CalculationsTextBuilder.BuildRows(run, parameters, "Manual", null),
                        ResultsPanelViewModel.BuildTraceRows(outcome.FullTraceEvents), full);
                }
            }
        }
        if (folder != null) File.WriteAllLines(Path.Combine(folder, "wait-check.csv"), lines);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ManualNetworksMatchBetweenRateAndMeanInputs(int stages)
    {
        var config = new ConfigPanelViewModel
        {
            SourceMode = DataSourceMode.EnterManually, AdvancedIsOptionalEnabled = true,
            PriorityEnabled = true, PriorityWeights = "0.2,0.3,0.5"
        };
        config.StageCount.Value = stages.ToString();
        config.Seed.Value = "42";
        config.ManualLambda.Value = "4.5";
        foreach (var stage in config.StageRows)
        {
            stage.MuValue = "9.2";
            stage.Servers.Value = "1";
            stage.Discipline = QueueDiscipline.NonPreemptive;
        }
        var rates = SimulationCoordinator.Run(config.TryBuildRunParameters()!, null).Result!;
        config.ParameterMode = OpdSimulator.Data.Parameters.ParameterMode.MeanWise;
        config.ManualLambda.Value = (1 / 4.5).ToString("R");
        foreach (var stage in config.StageRows) stage.MuValue = (1 / 9.2).ToString("R");
        var means = SimulationCoordinator.Run(config.TryBuildRunParameters()!, null).Result!;
        Assert.Equal(stages, means.StageMetrics.Count);
        Assert.Equal(23, means.TotalPatientsServed);
        Assert.Equal(rates.AverageWaitMinutes, means.AverageWaitMinutes, 9);
        Assert.Equal(rates.OperatingTimeMinutes, means.OperatingTimeMinutes, 9);
        Assert.Equal(means.Patients.Average(p => p.Wait), means.AverageWaitMinutes, 9);
    }

    [Fact]
    public void FractionalWaitRemainsVisible()
    {
        Assert.NotEqual("0", MinuteDisplay.Precise(.000012));
        Assert.Equal("0.125", new MetricRow("Average wait Wq (min)", "0.125").DisplayValue);
    }
}
