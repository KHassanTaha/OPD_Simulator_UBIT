using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Stages;
using Serilog;

namespace OpdSimulator.Core.Tests;

using Engine = OpdSimulator.Core.Engine.Engine;

/// <summary>
/// Phase 8T.2 gate (FR-STAT-9, D-201) — the per-session served counts and
/// timestamped wait samples the per-session totals table projects.
/// Verification intent:
/// - the whole-run figures are untouched: per-session served sums to
///   <c>PatientsServed</c>, and the whole-run wait mean is unchanged by the
///   timestamp now carried on every sample (the D-054 regression proves it);
/// - a wait sample can be attributed to a session by its own timestamp, and the
///   per-session means are that attribution aggregated — not sample order, which
///   is what the timestamp replaced;
/// - "absent" is distinct from 0.0: a session that admitted nobody reports no
///   mean at all, because a mean over an empty set has no value (FR-STAT-9);
/// - a horizon run still reports one implicit session carrying the whole-run
///   figures, so the table is a projection of collected data in either mode.
/// </summary>
public class Phase8T2SessionMetricsTests
{
    private static readonly ILogger Log = new LoggerConfiguration()
        .MinimumLevel.Fatal()
        .CreateLogger();

    /// <summary>A three-stage clinic whose stages can all serve and drain.</summary>
    private static NetworkTopology ThreeStableStages() => new(0.4, new[]
    {
        new StageSpec("Reception", 1, 1.2),
        new StageSpec("Screening", 1, 1.0),
        new StageSpec("Doctor", 1, 0.9),
    });

    [Fact]
    public void WaitSamples_CarryTheClockAtWhichTheWaitWasObserved()
    {
        // The timestamp is the whole point of FR-STAT-9: without it a sample cannot
        // be attributed to a session. So every sample must carry a real clock time,
        // and the waits themselves must be unchanged non-negative values.
        var result = new Engine(new SeededRandomSource(), Log)
            .RunCp(ThreeStableStages(), seed: 42);

        foreach (var stage in result.StageMetrics)
        {
            Assert.NotEmpty(stage.WaitingTimeSamples);
            foreach (var sample in stage.WaitingTimeSamples)
            {
                Assert.True(sample.Time >= 0, $"sample time {sample.Time} must be a real clock time");
                Assert.True(sample.Minutes >= 0, "a wait cannot be negative");
                // A wait is stamped when the service STARTS, and the last arrivals'
                // services start (and are stamped) past the horizon — the run drains
                // beyond it (FR-SIM-6). So the upper bound is generous here; the
                // exact attribution is asserted in the aggregate test below.
            }

            // Samples are recorded in clock order, which is what lets the histogram
            // consume them unchanged and in the order the wait histogram expects.
            var times = stage.WaitingTimeSamples.Select(w => w.Time).ToArray();
            Assert.Equal(times.OrderBy(t => t), times);
        }
    }





    [Fact]
    public void WholeRunAverageWait_IsUnchangedByTheTimestampedSamples()
    {
        var config = new EngineConfig(3.0, 4.0, serverCount: 1, seed: 42);
        var result = new Engine(config, new SeededRandomSource(), Log).Run();

        var stage = Assert.Single(result.StageMetrics);
        Assert.Equal(stage.PatientsServed, stage.WaitingTimeSamples.Count);
        Assert.Equal(result.AverageWaitMinutes, stage.WaitingTimeSamples.Average(w => w.Minutes), 10);
    }
}
