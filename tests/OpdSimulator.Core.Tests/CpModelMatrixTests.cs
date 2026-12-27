using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Stages;
using Serilog;
using Xunit;
using SimulatorEngine = OpdSimulator.Core.Engine.Engine;

namespace OpdSimulator.Core.Tests;

public class CpModelMatrixTests
{
    public static IEnumerable<object[]> Models =>
        from arrival in Enum.GetValues<DistributionFamily>()
        from service in Enum.GetValues<DistributionFamily>()
        from servers in Enumerable.Range(1, 5)
        select new object[] { arrival, service, servers };

    [Theory]
    [MemberData(nameof(Models))]
    public void RunAndReplay(DistributionFamily arrival, DistributionFamily service, int servers)
    {
        static DistributionSpec Spec(DistributionFamily family, double mean) =>
            DistributionSpecOperations.Create(family, mean,
                family == DistributionFamily.Gamma ? 2 : mean / 4);

        var network = new NetworkTopology(2.89, new[] {
            new StageSpec("Reception", servers, 4, Spec(service, .25))
        }, arrivalDistribution: Spec(arrival, 1 / 2.89));
        var engine = new SimulatorEngine(new SeededRandomSource(), Log.Logger);
        var run = engine.RunCp(network, 42);
        var stage = Assert.Single(run.StageMetrics);
        Assert.Equal(18, stage.PatientsServed);
        Assert.Equal(18, run.GeneratedInterArrivalSamples.Count);
        Assert.Equal(18, run.GeneratedServiceSamplesByStage[0].Count);
        Assert.Equal(servers, stage.PerServerUtilisation.Count);
        Assert.All(stage.PerServerUtilisation, u => Assert.InRange(u, 0, 1));
        Assert.All(run.Patients, p => Assert.True(p.Exit > p.Arrival));
        Assert.Equal(run.Patients.Max(p => p.Exit), run.OperatingTimeMinutes);
        Assert.Equal(0, run.Cp!.Events.Last().Pending);
        Assert.Equal(run.Intervals, engine.RunCp(network, run.Seed).Intervals);
    }
}
