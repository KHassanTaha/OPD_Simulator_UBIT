using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Queues;
using OpdSimulator.Core.Stages;
using Serilog;
using SimulatorEngine = OpdSimulator.Core.Engine.Engine;

namespace OpdSimulator.Core.Tests;

public sealed class PriorityNetworkTests
{
    [Theory]
    [InlineData(QueueDiscipline.Fifo, 2.0, 4.0, 0)]
    [InlineData(QueueDiscipline.NonPreemptive, 2.0, 4.0, 0)]
    [InlineData(QueueDiscipline.Preemptive, 4.0, 2.5, 1)]
    public void PriorityResumesTheOriginalServiceDraw(QueueDiscipline discipline, double firstExit, double secondExit, int interrupts)
    {
        var rng = new Scripted(.9, Math.Exp(-.1), .1, Math.Exp(-2));
        var topology = new NetworkTopology(.2, new[]
        {
            new StageSpec("Screening", 1, .5, new DistributionSpec(DistributionFamily.Deterministic, Mean: 2))
            { Discipline = discipline }
        }) { PriorityWeights = new[] { .5, .5 } };

        var result = new SimulatorEngine(rng, Log.Logger).Run(topology, horizonMinutes: 1.5);
        Assert.Equal(2, result.TotalPatientsServed);
        Assert.Equal(firstExit, result.Patients[0].Exit!.Value, 8);
        Assert.Equal(secondExit, result.Patients[1].Exit!.Value, 8);
        Assert.Equal(interrupts, result.Patients[0].Interruptions);
        Assert.Equal(2, result.GeneratedServiceSamplesByStage[0].Count);
        Assert.Equal(4, result.OperatingTimeMinutes, 8);
        Assert.Equal(1, result.StageMetrics[0].StageUtilisation, 8);
    }

    [Fact]
    public void NonPreemptivePriorityOvertakesWaitingButNeverInService()
    {
        var rng = new Scripted(.9, Math.Exp(-.05), .9, Math.Exp(-.05), .1, Math.Exp(-2));
        var stage = new StageSpec("Screening", 1, .5, new DistributionSpec(DistributionFamily.Deterministic, Mean: 2))
        { Discipline = QueueDiscipline.NonPreemptive };
        var result = new SimulatorEngine(rng, Log.Logger).Run(
            new NetworkTopology(.2, new[] { stage }) { PriorityWeights = new[] { .5, .5 } }, horizonMinutes: 1);
        Assert.Equal(new[] { 1, 3, 2 }, result.Patients.OrderBy(p => p.Exit).Select(p => p.PatientId));
        Assert.All(result.Patients, patient => Assert.Equal(0, patient.Interruptions));
    }

    [Theory]
    [InlineData(QueueDiscipline.Fifo)]
    [InlineData(QueueDiscipline.NonPreemptive)]
    [InlineData(QueueDiscipline.Preemptive)]
    public void EqualPriorityPreservesFifo(QueueDiscipline discipline)
    {
        var queue = new OpdSimulator.Core.Queues.Queue(discipline);
        queue.Enqueue(new OpdSimulator.Core.Patients.Patient(1, 0, 0) { Priority = 2 });
        queue.Enqueue(new OpdSimulator.Core.Patients.Patient(2, 0, 0) { Priority = 2 });
        Assert.Equal(1, queue.Dequeue().Id);
        Assert.Equal(2, queue.Dequeue().Id);
    }

    [Fact]
    public void InterruptedPatientRetainsOriginalEqualPriorityPosition()
    {
        var queue = new OpdSimulator.Core.Queues.Queue(QueueDiscipline.Preemptive);
        var later = new OpdSimulator.Core.Patients.Patient(2, 1, 0) { Priority = 3, StageArrivalOrder = 2 };
        var interrupted = new OpdSimulator.Core.Patients.Patient(1, 0, 0)
            { Priority = 3, StageArrivalOrder = 1, RemainingService = 1, InterruptedAt = 2 };
        queue.Enqueue(later);
        queue.Enqueue(interrupted);
        Assert.Same(interrupted, queue.Dequeue());
        Assert.Same(later, queue.Dequeue());
    }

    [Fact]
    public void MultiServerPreemptionPreservesWorkAndConservation()
    {
        var rng = new Scripted(.9, Math.Exp(-.05), .9, Math.Exp(-.05), .1, Math.Exp(-2));
        var stage = new StageSpec("Screening", 2, .5, new DistributionSpec(DistributionFamily.Deterministic, Mean: 2))
        { Discipline = QueueDiscipline.Preemptive };
        var topology = new NetworkTopology(.2, new[] { stage }) { PriorityWeights = new[] { .5, .5 } };
        var result = new SimulatorEngine(rng, Log.Logger, new OpdSimulator.Core.Servers.LowestIdSelection())
            .Run(topology, horizonMinutes: 1);
        Assert.Equal(3, result.TotalPatientsServed);
        Assert.Equal(3, result.GeneratedServiceSamplesByStage[0].Count);
        Assert.Equal(1, result.Patients.Sum(patient => patient.Interruptions));
        Assert.Equal(6, result.StageMetrics[0].PerServerUtilisation.Sum() * result.OperatingTimeMinutes, 8);
        Assert.All(result.StageMetrics[0].PerServerUtilisation, utilisation => Assert.InRange(utilisation, 0, 1));
    }

    [Fact]
    public void CompletionAtTheSameTimestampDoesNotCausePreemption()
    {
        var stage = new StageSpec("Screening", 2, 2) { Discipline = QueueDiscipline.Preemptive };
        var rng = new Scripted(.9, Math.Exp(-4), .9, Math.Exp(-6), .1, Math.Exp(-2));
        var topology = new NetworkTopology(1.0, new[] { stage }, arrivalDistribution:
            new DistributionSpec(DistributionFamily.Deterministic, Mean: 1))
            { PriorityWeights = new[] { .5, .5 } };
        var result = new SimulatorEngine(rng, Log.Logger, new OpdSimulator.Core.Servers.LowestIdSelection())
            .Run(topology, horizonMinutes: 2.1);
        Assert.Equal(3, result.TotalPatientsServed);
        Assert.Equal(0, result.Patients.Sum(patient => patient.Interruptions));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConnectedStagesHaveOneExternalArrivalStream(int stageCount)
    {
        var stages = Enumerable.Range(1, stageCount).Select(i => new StageSpec("Stage " + i, 1, 1,
            new DistributionSpec(DistributionFamily.Deterministic, Mean: 1))).ToArray();
        var topology = new NetworkTopology(.1, stages, arrivalDistribution:
            new DistributionSpec(DistributionFamily.Deterministic, Mean: 10));
        var trace = new TestTraceSink();
        var result = new SimulatorEngine(new SeededRandomSource(), Log.Logger).Run(topology, horizonMinutes: 21, traceSink: trace);
        foreach (var route in trace.Events.Where(e => e.Type == OpdSimulator.Core.Trace.TraceEventType.Route))
            Assert.Contains(trace.Events, e => e.Type == OpdSimulator.Core.Trace.TraceEventType.EndService &&
                e.PatientId == route.PatientId && e.Time == route.Time);
        Assert.Equal(3, trace.Events.Count(e => e.Type == OpdSimulator.Core.Trace.TraceEventType.Arrival));
        Assert.Equal(3, result.Patients.Count);
        Assert.All(result.StageMetrics, stage => Assert.Equal(3, stage.ObservedArrivals));
        Assert.All(result.Patients, p => Assert.Equal(stageCount, p.Exit!.Value - p.Arrival, 8));
        Assert.Equal(2, result.GeneratedInterArrivalSamples.Count);
    }

    [Fact]
    public void CalendarPriorityConservationAndReproducibility()
    {
        var topology = new NetworkTopology(.4, new[]
        {
            new StageSpec("Reception", 2, 1) { Discipline = QueueDiscipline.Preemptive },
            new StageSpec("Screening", 2, 1) { Discipline = QueueDiscipline.NonPreemptive },
            new StageSpec("Doctor", 2, 1) { Discipline = QueueDiscipline.Preemptive }
        }, exitStageIndex: 1, exitProbability: .4, bypassProbability: .2, bypassStageIndex: 1, bypassDestinationIndex: 2)
        { PriorityWeights = new[] { .3, .7 } };
        var engine = new SimulatorEngine(new SeededRandomSource(), Log.Logger);
        var first = engine.Run(topology, new OpdSimulator.Core.Calendar.ClinicCalendar(), generatorDays: 1, seed: 17, dailyCap: 10);
        var second = engine.Run(topology, new OpdSimulator.Core.Calendar.ClinicCalendar(), generatorDays: 1, seed: 17, dailyCap: 10);
        Assert.Equal(first.Patients, second.Patients);
        Assert.Equal(first.Patients.Count, first.TotalPatientsServed + first.NotAdmittedArrivals);
        Assert.Equal(first.NotAdmittedArrivals, first.PriorityStatistics.Sum(level => level.Blocked));
        Assert.True(first.NotAdmittedArrivals > 0);
        Assert.Equal(.4, topology.OfferedArrivalRate(0), 8);
        Assert.Equal(.32, topology.OfferedArrivalRate(1), 8);
        Assert.Equal(.272, topology.OfferedArrivalRate(2), 8);
    }

    [Fact]
    public void RejectFourStages()
    {
        Assert.Throws<ArgumentException>(() => new NetworkTopology(.1,
            Enumerable.Range(1, 4).Select(i => new StageSpec("S" + i, 1, 1)).ToArray()));
    }

    private sealed class TestTraceSink : OpdSimulator.Core.Trace.ITraceSink
    {
        public List<OpdSimulator.Core.Trace.TraceEvent> Events { get; } = new();
        public void Write(OpdSimulator.Core.Trace.TraceEvent traceEvent) => Events.Add(traceEvent);
        public void Flush() { }
    }

    private sealed class Scripted(params double[] values) : IRandomSource
    {
        private int _index;
        public void SetSeed(int seed) => _index = 0;
        public double NextDouble() => values[_index++];
    }
}
