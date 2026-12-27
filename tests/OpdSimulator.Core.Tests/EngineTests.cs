using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Servers;
using OpdSimulator.Core.Stages;
using Serilog;

namespace OpdSimulator.Core.Tests;

using Engine = OpdSimulator.Core.Engine.Engine;

/// <summary>
/// Integration tests for <see cref="Engine"/>: determinism (NFR-4) and
/// validation against the analytical M/M/1 result (CONTEXT §8).
/// </summary>
public class EngineTests
{
    private static readonly ILogger Log = new LoggerConfiguration()
        .MinimumLevel.Warning()
        .CreateLogger();

    [Fact]
    public void Run_SameSeed_TwoRuns_ProduceIdenticalResults()
    {
        var config = new EngineConfig(3.0, 4.0, serverCount: 1, seed: 42);

        var first = new Engine(config, new SeededRandomSource(), Log).Run();
        var second = new Engine(config, new SeededRandomSource(), Log).Run();

        Assert.Equal(first.TotalPatientsServed, second.TotalPatientsServed);
        Assert.Equal(first.AverageWaitMinutes, second.AverageWaitMinutes);
        Assert.Equal(first.AverageQueueLength, second.AverageQueueLength);
        Assert.Equal(first.AverageSystemTimeMinutes, second.AverageSystemTimeMinutes);
        Assert.Equal(first.StageUtilisation, second.StageUtilisation);
        Assert.Equal(first.ThroughputPerMinute, second.ThroughputPerMinute);
        Assert.Equal(first.PerServerUtilisation, second.PerServerUtilisation);
    }

    [Fact]
    public void Run_MatchesAnalyticalMM1_AverageWaitWithin15Percent()
    {
        const double lambda = 7500;
        const double mu = 10000;
        var config = new EngineConfig(lambda, mu, serverCount: 1, seed: 42);

        var result = new Engine(config, new SeededRandomSource(), Log).Run();

        double rho = lambda / mu;
        double analyticalWait = rho / (mu - lambda);

        Assert.InRange(result.AverageWaitMinutes,
            analyticalWait * 0.85, analyticalWait * 1.15);
    }

    [Fact]
    public void Run_StableConfig_ProducesSaneUtilisation()
    {
        var config = new EngineConfig(3.0, 4.0, serverCount: 1, seed: 42);
        var result = new Engine(config, new SeededRandomSource(), Log).Run();

        Assert.True(result.TotalPatientsServed > 0);
        Assert.InRange(result.StageUtilisation, 0.0, 1.0);
        Assert.All(result.PerServerUtilisation, u => Assert.InRange(u, 0.0, 1.0));
        Assert.Equal(1, result.PerServerUtilisation.Count);
    }

    [Fact]
    public void Run_StableConfig_ThroughputApproachesArrivalRate()
    {
        var config = new EngineConfig(3000, 4000, serverCount: 1, seed: 42);
        var result = new Engine(config, new SeededRandomSource(), Log).Run();

        Assert.InRange(result.ThroughputPerMinute, 2700, 3300);
    }

    [Fact]
    public void Run_M1Regression_SingleStage_GoldenValues()
    {
        var config = new EngineConfig(3.0, 4.0, serverCount: 1, seed: 42);
        var result = new Engine(config, new SeededRandomSource(), Log).Run();

        Assert.Equal(19, result.TotalPatientsServed);
        Assert.Equal(0.12227245024333153, result.AverageWaitMinutes, 12);
        Assert.Equal(1, result.StageMetrics.Count);
        Assert.Equal(config.StageName, result.StageMetrics[0].StageName);
    }

    [Fact]
    public void Run_SamplesWaitingTimesAndQueueSeries_ForP2Charts()
    {
        // FR-UI-4 P2: waiting-time histograms and queue-length-over-time need
        // the raw per-patient samples, not just the aggregates. This guards
        // that the engine actually records them (and that a rerun on the same
        // seed returns the same count, so the charts stay reproducible).
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 10.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 4.0),
        }, exitStageIndex: 0, exitProbability: 0.0);

        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 42);

        Assert.Equal(2, result.StageMetrics.Count);
        foreach (var stage in result.StageMetrics)
        {
            Assert.NotEmpty(stage.WaitingTimeSamples);
            Assert.Equal(stage.PatientsServed, stage.WaitingTimeSamples.Count);
            Assert.All(stage.WaitingTimeSamples, w => Assert.True(w.Minutes >= 0, "Waiting times cannot be negative"));
            Assert.NotEmpty(stage.QueueLengthSeries);
            Assert.All(stage.QueueLengthSeries, p => Assert.True(p.Time >= 0 && p.Length >= 0));
        }
    }

    [Fact]
    public void Run_WaitingTimeSamplesStartFromZero_AndAreUnchangedByLaterRuns()
    {
        // A second run on the same seed must yield the same first waiting-time
        // sample — the per-run buffers must not leak state between runs.
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 6.0),
        }, exitStageIndex: 0, exitProbability: 0.0);

        SimulationResult RunOnce() => new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 7);

        var first = RunOnce().StageMetrics[0];
        var second = RunOnce().StageMetrics[0];

        Assert.NotEmpty(first.WaitingTimeSamples);
        Assert.Equal(first.WaitingTimeSamples[0], second.WaitingTimeSamples[0]);
        Assert.Equal(first.QueueLengthSeries.Count, second.QueueLengthSeries.Count);
    }

    [Fact]
    public void Run_ClinicNetwork_ProducesPerStageMetrics()
    {
        // Reception(c=1, μ=10) → Screening(c=2, μ=4) → Doctor(c=3, μ=1.6),
        // p_exit = 0.4. All stable: ρ_R = 0.30, ρ_S = 0.375, ρ_D = 3·0.6/4.8 = 0.375.
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 10.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 4.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 1.6),
        }, exitStageIndex: 1, exitProbability: 0.4);

        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 42);

        Assert.Equal(3, result.StageMetrics.Count);
        Assert.Equal("Reception", result.StageMetrics[0].StageName);
        Assert.Equal(0.30, result.StageMetrics[0].Rho, 3);

        // Routing-derived effective rates (D-007): λ_screening = λ0, λ_doctor = λ0·(1−p_exit).
        Assert.Equal(3.0, result.StageMetrics[1].ArrivalRate, 3);
        Assert.Equal(1.8, result.StageMetrics[2].ArrivalRate, 3);

        // Every stage saw work and every utilisation stays inside [0, 1] (FR-VAL-2).
        Assert.All(result.StageMetrics, m => Assert.True(m.PatientsServed > 0, $"{m.StageName} must serve at least one patient"));
        Assert.All(result.StageMetrics, m => Assert.InRange(m.StageUtilisation, 0.0, 1.0));
        Assert.All(result.StageMetrics, m => Assert.All(m.PerServerUtilisation, u => Assert.InRange(u, 0.0, 1.0)));
    }

    [Fact]
    public void Run_ClinicNetwork_ExitProbability_RoutesOnlyFractionToDoctor()
    {
        // p_exit = 0.6 ⇒ 40% of screening completions continue to Doctor, so the
        // doctor stage must see strictly fewer patients than screening.
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 10.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 4.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 1.6),
        }, exitStageIndex: 1, exitProbability: 0.6);

        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 42);

        int screening = result.StageMetrics[1].PatientsServed;
        int doctor = result.StageMetrics[2].PatientsServed;

        Assert.True(doctor > 0, "some patients must reach the doctor stage");
        Assert.True(doctor < screening, "only the continuation fraction may reach the doctor stage");
        Assert.InRange((double)doctor / screening, 0.30, 0.50); // ≈ 0.40, wide band for sampling noise
        Assert.True(result.TotalPatientsServed >= doctor, "completed patients = doctor completions + screening exits");
    }

    [Fact]
    public void Run_Network_DoctorOnlyUnstable_RefusesWithStageRho()
    {
        // λ0 = 3, p_exit = 0.4: Reception ρ = 3/10 = 0.30, Screening ρ = 3/8 = 0.375,
        // Doctor ρ = 3·(1−0.4)/(3·0.5) = 1.20 ≥ 1 — the ONLY unstable stage. The
        // refusal must name it and its routing-derived λ (D-007): 1.8 = λ0·(1−p).
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 10.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 4.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 0.5),
        }, exitStageIndex: 1, exitProbability: 0.4);

        var ex = Assert.Throws<UnstableSystemException>(
            () => new Engine(new SeededRandomSource(), Log).RunCp(topology, seed: 42));

        Assert.Equal("Doctor", ex.StageName);
        Assert.Equal(1.2, ex.Rho, 3);
        Assert.Contains("Doctor", ex.Message);
        Assert.Contains("1.20", ex.Message);
        Assert.Contains("λ = 1.800", ex.Message);   // λ_doctor = λ0·(1 − p_exit)
        Assert.DoesNotContain("Reception is unstable", ex.Message);
        Assert.DoesNotContain("Screening is unstable", ex.Message);
    }

    [Fact]
    public void Run_Network_MultipleStagesUnstable_ListsEveryStage()
    {
        // Reception ρ = 3/(1·1) = 3.0 and Screening ρ = 3/(2·1) = 1.5 — both over
        // the bound, Doctor ρ = 3·(1−0.4)/(3·1) = 0.6 stable. The refusal must
        // list BOTH offenders with their derived λᵢ and cᵢ (FR-VAL-1).
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 1.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 1.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 1.0),
        }, exitStageIndex: 1, exitProbability: 0.4);

        var ex = Assert.Throws<UnstableSystemException>(
            () => new Engine(new SeededRandomSource(), Log).RunCp(topology, seed: 42));

        Assert.Contains("Reception", ex.Message);
        Assert.Contains("Screening", ex.Message);
        Assert.Contains("3.00", ex.Message);  // Reception ρ
        Assert.Contains("1.50", ex.Message);  // Screening ρ
        Assert.Contains("c = 1", ex.Message);
        Assert.Contains("c = 2", ex.Message);
        Assert.Equal("Reception", ex.StageName); // first offender wins the exception's payload
    }

    [Fact]
    public void Run_NetworkAllStable_RunsAndReportsRhoPerStage()
    {
        var topology = new NetworkTopology(3.0, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 10.0),
            new StageSpec("Screening", serverCount: 2, serviceRate: 4.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 1.6),
        }, exitStageIndex: 1, exitProbability: 0.4);

        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 42);

        Assert.Equal(3, result.StageMetrics.Count);
        Assert.Equal(0.30, result.StageMetrics[0].Rho, 3);
        Assert.Equal(0.375, result.StageMetrics[1].Rho, 3);
        Assert.Equal(0.375, result.StageMetrics[2].Rho, 3); // 1.8/(3·1.6)
    }

    [Fact]
    public void Run_NetworkSymmetricServers2_RandomSelection_BalancesUtilisation()
    {
        var topology = NetworkTopology.CreateSingleStage(2000, 4000, serverCount: 2, stageName: "Reception");
        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(topology, seed: 42);

        double diff = Math.Abs(result.PerServerUtilisation[0] - result.PerServerUtilisation[1]);
        Assert.True(diff < 0.10, $"random selection must balance identical servers (|util0 − util1| = {diff:F4})");
    }

    [Fact]
    public void Run_NetworkSymmetricServers2_LowestIdPolicy_RecreatesImbalance()
    {
        // Negative control for the same threshold: the old lowest-ID policy
        // (latent M1 bug, D-017) must exceed 0.10 in the same low-load regime,
        // proving the flag catches it.
        var topology = NetworkTopology.CreateSingleStage(2.0, 4.0, serverCount: 2, stageName: "Reception");
        var engine = new Engine(new SeededRandomSource(), Log, serverSelection: new LowestIdSelection());
        var result = engine.RunCp(topology, seed: 42);

        double diff = Math.Abs(result.PerServerUtilisation[0] - result.PerServerUtilisation[1]);
        Assert.True(diff >= 0.10, $"lowest-ID assignment must produce a palpable imbalance (|util0 − util1| = {diff:F4})");
    }


    private static NetworkTopology ClinicNetwork()
        // λ0 = 0.5/min; Reception ρ = 0.5/1.5 = 0.33, Screening ρ = 0.5/2 = 0.25,
        // Doctor ρ = 0.5·(1−0.3)/(3·0.8) = 0.35/2.4 ≈ 0.146 — all stable.
        => new NetworkTopology(0.5, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 1.5),
            new StageSpec("Screening", serverCount: 2, serviceRate: 1.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 0.8),
        }, exitStageIndex: 1, exitProbability: 0.3);






}
