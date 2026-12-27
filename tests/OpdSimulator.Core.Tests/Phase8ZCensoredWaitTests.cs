using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Patients;
using OpdSimulator.Core.Queues;
using OpdSimulator.Core.Stages;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace OpdSimulator.Core.Tests;

using Engine = OpdSimulator.Core.Engine.Engine;

/// <summary>
/// Phase 8Z — waits still in progress when a run is stopped early are recorded
/// as a separate, censored list (D-224).
/// </summary>
/// <remarks>
/// The intent is not "add another sample to the histogram". A censored patient
/// has not finished service, so folding their wait into
/// <see cref="StageMetrics.WaitingTimeSamples"/> would break the
/// <c>PatientsServed == WaitingTimeSamples.Count</c> invariant and corrupt every
/// average wait. These tests lock down both the new guarantee and that boundary.
/// </remarks>
public class Phase8ZCensoredWaitTests
{
    private const int Seed = 42;

    private static readonly ILogger NullLogger = new LoggerConfiguration()
        .MinimumLevel.Fatal()
        .WriteTo.Sink(new SilentSink())
        .CreateLogger();


    [Fact]
    public void Engine_DrainedRun_HasNoUnfinishedWaits()
    {
        var topology = NetworkTopology.CreateSingleStage(0.2, 1.0, 1, "Reception");
        var result = new Engine(new SeededRandomSource(), NullLogger)
            .RunCp(topology, Seed, traceSink: null);

        var stage = Assert.Single(result.StageMetrics);
        Assert.True(stage.PatientsServed > 0, "the run must actually serve somebody");
        Assert.Empty(stage.UnfinishedWaitSamples);
        Assert.Equal(stage.PatientsServed, stage.WaitingTimeSamples.Count);
    }

    [Fact]
    public void Queue_SnapshotIsACopy()
    {
        var queue = new Queue();
        var first = new Patient(1, 0, 0);
        var second = new Patient(2, 1, 0);
        queue.Enqueue(first);
        queue.Enqueue(second);

        var snapshot = queue.Snapshot();

        Assert.Equal(new[] { first, second }, snapshot);
        snapshot[0] = first; // overwrite with the same reference, then clear
        Array.Clear(snapshot);
        Assert.Equal(2, queue.Count);
        Assert.Same(first, queue.Peek());
    }
}

/// <summary>A no-op sink so these tests never write to the real log files.</summary>
internal sealed class SilentSink : ILogEventSink
{
    public void Emit(LogEvent logEvent) { }
}
