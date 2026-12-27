using System.Globalization;
using OpdSimulator.Core.Engine;

namespace OpdSimulator.App.Services;

/// <summary>One set of run-derived tables shared by the desktop and PDF.</summary>
public sealed record CpTable(string Name, string[] Headers, IEnumerable<string[]> Records)
{
    public string Header => Format(Headers);
    public IEnumerable<string> Lines => Records.Select(Format);
    private static string Format(string[] cells) =>
        string.Join("  ", cells.Select(value => value.PadRight(15)));
}

public sealed class CpReport
{
    public const string Title = "CP-Based Patient Limit with Stochastic Timings";
    public IReadOnlyList<CpStep> Steps { get; }
    public sealed record CpStep(string Label, string Detail);
    public IReadOnlyList<CpTable> Tables { get; }

    public static string Summary(SimulationResult result) =>
        $"First CP rounding to 1.000000000 sets a fixed count of {result.Cp!.Count} patients. " +
        $"After all exits the FEL is empty. Final departure at {Time(result.OperatingTimeMinutes)} min.";

    private static string Time(double x) => x.ToString("F6", CultureInfo.InvariantCulture);

    private static string Probability(double p) =>
        p.ToString(p is > 0 and < 0.0000000005 ? "E4" : "F9", CultureInfo.InvariantCulture);

    public CpReport(SimulationResult result)
    {
        var cp = result.Cp!;
        string rate = result.Topology!.ArrivalRate.ToString("G12", CultureInfo.InvariantCulture);
        Steps = new CpStep[]
        {
            new("Arrival rate", $"λ = {rate} patients per minute. The Poisson mean covers one minute."),
            new("Probability", $"P(X = x) = exp(−λ) × λ^x / x!   •   P(0) = {Probability(cp.Rows[0].Probability)}"),
            new("Next count", $"P(1) = P(0) × λ = {Probability(cp.Rows[1].Probability)}"),
            new("Cumulative probability", $"CP(x) = CP(x − 1) + P(X = x). Start with CP(0) = P(0)."),
            new("Patient limit", $"CP({cp.Count - 1}) = {cp.Rows[^2].Cumulative:F9}. CP({cp.Count}) first rounds to 1.000000000. Generate {cp.Count} patients."),
            new("Final departure", $"{result.OperatingTimeMinutes:F3} min. All patients have exited and the event list is empty. Seed {result.Seed}.")
        };
        Tables = new CpTable[]
        {
            new("Poisson cumulative probability", new[] { "x", "P(X = x)", "CP(x)" },
                cp.Rows.Select(row => new[] { row.Count.ToString(), row.Probability.ToString("G10", CultureInfo.InvariantCulture),
                    row.Cumulative.ToString("F9", CultureInfo.InvariantCulture) })),
            new("Arrivals and exits", new[] { "Patient", "Gap", "Arrival", "Exit" },
                result.Patients.Select(p => new[] { $"P{p.PatientId}", Time(result.GeneratedInterArrivalSamples[p.PatientId - 1]),
                    Time(p.Arrival), Time(p.Exit!.Value) })),
            new("Service segments", new[] { "Patient", "Stage", "Start", "End", "Service" },
                result.Intervals.Select(s => new[] { $"P{s.Patient}", result.StageMetrics[s.Stage].StageName,
                    Time(s.Start), Time(s.End), Time(s.End - s.Start) })),
            new("Uniform random numbers in draw order", new[] { "Draw", "Patient", "Purpose", "Stage", "U" },
                cp.Draws.Select((u, i) => new[] { (i + 1).ToString(), $"P{u.Patient}", u.Purpose, u.Stage ?? "-", u.Value.ToString("G17", CultureInfo.InvariantCulture) })),
            new("Future Event List (FEL) changes", new[] { "Action", "Event time", "Event", "Patient", "Pending" },
                cp.Events.Select(e => new[] { e.Scheduled ? "Schedule" : "Remove", Time(e.Item.Time),
                    e.Item.Type.ToString(), $"P{e.Item.PatientId}", e.Pending.ToString() }))
        };
    }
}
