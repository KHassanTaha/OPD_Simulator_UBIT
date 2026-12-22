using OpdSimulator.Core.Engine;

namespace OpdSimulator.App.Services;

internal sealed record RunChart(string Title, string Caption, (string Name, double Value)[] Points, bool Percent = false)
{
    internal double Scale => Percent ? 1 : Math.Max(1e-12, Points.Max(p => p.Value));
    internal string Format(double value) => Percent ? $"{value:P1}" : Title.Contains("(min)") ? $"{value:F0}" : $"{value:0.###}";
}

// Both outputs use the same snapshot and the same units.
internal sealed class RunVisuals(SimulationResult run)
{
    internal const string WaitNote = "Minutes. N/A = not visited. * includes ongoing wait at the stop clock. Each wait ends at start or resume. Service is excluded.";
    internal const string TimelineNote = "Simulation minutes from zero. Each lane shows one server. Alternating shades separate service segments. Gaps indicate idle time.";
    internal string[] Headers => new[] { "Patient", "Priority", "Arrival", "Exit", "Interruptions", "Outcome" }
        .Concat(run.StageMetrics.Select(s => s.StageName + " wait")).Append("Total wait").ToArray();

    internal IEnumerable<string[]> Patients(bool wholeMinutes = false)
    {
        string format = wholeMinutes ? "F0" : "F3";
        var visits = run.Intervals.ToLookup(i => i.Patient);
        foreach (var p in run.Patients)
        {
            var parts = visits[p.PatientId];
            string Wait(IEnumerable<ServiceInterval> items) => !items.Any() ? "N/A" :
                items.Sum(i => i.Start - i.Entered).ToString(format) + (items.Any(i => i.Server == null) ? "*" : "");
            yield return new[] { p.PatientId.ToString(), p.Priority.ToString(), p.Arrival.ToString(format),
                p.Exit?.ToString(format) ?? "N/A", p.Interruptions.ToString(),
                p.Blocked ? "Blocked" : p.Exit.HasValue ? "Completed" : "Unfinished" }
                .Concat(run.StageMetrics.Select((_, index) => Wait(parts.Where(i => i.Stage == index))))
                .Append(Wait(parts)).ToArray();
        }
    }

    internal IEnumerable<RunChart> Charts()
    {
        var stages = run.StageMetrics;
        if (stages.Count == 0) yield break;
        yield return new("Server utilisation", "Share of capacity spent busy. A full track represents 100%.",
            stages.Select(s => (s.StageName, s.StageUtilisation)).ToArray(), true);
        yield return new("Average wait (min)", "Longer bars mean more time queued before service or resumption.",
            stages.Select(s => (s.StageName, s.AverageWaitMinutes)).ToArray());
        yield return new("Average queue (patients)", "Time-weighted number waiting. Higher values indicate sustained congestion.",
            stages.Select(s => (s.StageName, s.AverageQueueLength)).ToArray());
        yield return new("Patient flow (arrivals)", "Visits per stage reflect bypass and early exits. One patient can visit several stages.",
            stages.Select(s => (s.StageName, (double)s.ObservedArrivals)).ToArray());
        yield return new("Stage performance (patients served)", "Completed visits per stage. Compare with arrivals to identify outstanding work.",
            stages.Select(s => (s.StageName, (double)s.PatientsServed)).ToArray());
    }

    internal double Duration => run.Intervals.Select(i => i.End).DefaultIfEmpty().Max();
    internal IEnumerable<(string Label, ServiceInterval[] Parts)> Lanes()
    {
        foreach (var g in run.Intervals.Where(i => i.Server.HasValue).GroupBy(i => (i.Stage, i.Server))
                     .OrderBy(g => g.Key.Stage).ThenBy(g => g.Key.Server))
            yield return ($"{run.StageMetrics[g.Key.Stage].StageName} / S{g.Key.Server}", g.ToArray());
    }

    internal static IEnumerable<(string Name, string Role)> Credits => CourseInfo.Members.Select(name => (name, name switch
    {
        "Taha Hassan Khan" => "Core simulation and integration | Engine development, theory and chart integration.",
        "Syed Zayan Ali" => "Application and scheduling | Dashboard, priority scheduling and PDF export.",
        _ => "Domain and contribution awaiting confirmation."
    }));
}
