using OpdSimulator.Core.Engine;

namespace OpdSimulator.App.Services;

internal sealed record JourneyPart(string Name, string Color, double Start, double End)
{
    internal string Caption => $"{Name} {Start:F0}–{End:F0}";
}

internal sealed record Journey(PatientRecord Patient, JourneyPart[] Parts)
{
    internal string Label => $"P{Patient.PatientId}";
    internal string Outcome => Patient.Exit is double exit ? $"Exit {exit:F0}" :
        Patient.Blocked ? "Blocked" : "Unfinished";
    internal double Duration => (Patient.Exit ?? Parts.LastOrDefault()?.End ?? Patient.Arrival) - Patient.Arrival;
    internal string Description => string.Join("   /   ", Parts.Select(p => p.Caption).Append(Outcome));
}

// Geometry uses unrounded minutes. Relative time keeps short visits legible across multiple days.
internal sealed class JourneyChart
{
    internal const string Waiting = "#BD690C";
    internal const string Note = "Axis: minutes since arrival. Labels: simulation minutes, rounded. Short intervals may share a minute.";
    internal const int PageSize = 20;
    internal readonly (string Name, string Color)[] Legend;
    internal readonly Journey[] Rows;

    internal JourneyChart(SimulationResult result)
    {
        var stages = result.StageMetrics.Select((stage, i) => (Name: stage.StageName,
            Color: stage.StageName.Trim().ToLowerInvariant() switch
            {
                "reception" => "#2465B4", "screening" => "#008264", "doctor" => "#7447A8",
                _ => new[] { "#2465B4", "#008264", "#7447A8" }[i]
            })).ToArray();
        Legend = stages.Append(("Waiting", Waiting)).ToArray();
        var visits = result.Intervals.ToLookup(i => i.Patient);
        Rows = result.Patients.Select(patient =>
        {
            var parts = new List<JourneyPart>();
            foreach (var visit in visits[patient.PatientId])
            {
                var stage = stages[visit.Stage];
                if (visit.Start > visit.Entered)
                    parts.Add(new(visit.Server == null ? "Waiting" : "Wait", Waiting, visit.Entered, visit.Start));
                if (visit.Server != null)
                    parts.Add(new(stage.Name, stage.Color, visit.Start, visit.End));
            }
            return new Journey(patient, parts.ToArray());
        }).ToArray();
    }

    internal static double Scale(IEnumerable<Journey> rows) =>
        5 * Math.Max(1, Math.Ceiling(rows.Select(r => r.Duration).DefaultIfEmpty().Max() / 5));
}
