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

    internal JourneyChart(SimulationResult result, bool servers = false)
    {
        var stages = result.StageMetrics.Select((stage, i) => (Name: stage.StageName,
            Color: stage.StageName.Trim().ToLowerInvariant() switch
            {
                "reception" => "#2465B4", "screening" => "#008264", "doctor" => "#7447A8",
                _ => new[] { "#2465B4", "#008264", "#7447A8" }[i]
            })).ToArray();
        Servers = servers;
        if (servers)
        {
            Legend = stages.Append(("Idle", "#DCE4EA")).ToArray();
            Rows = Array.Empty<Journey>();
            _lanes = result.StageMetrics.SelectMany((stage, i) =>
                Enumerable.Range(0, stage.ServerCount).Select(id => (i, id))).ToArray();
            _windows = new();
            foreach (var visit in result.Intervals)
            {
                if (visit.Server is not int id || visit.End <= visit.Start) continue;
                var part = new JourneyPart($"P{visit.Patient}", stages[visit.Stage].Color, visit.Start, visit.End);
                // A crossing service occupies both windows, but its caption retains
                // the original bounds. Never include queued time as server work.
                for (int w = (int)(visit.Start / Window); w * Window < visit.End; w++)
                {
                    if (!_windows.TryGetValue(w, out var lanes)) _windows[w] = lanes = new();
                    var key = (visit.Stage, id);
                    if (!lanes.TryGetValue(key, out var parts)) lanes[key] = parts = new();
                    parts.Add(part);
                }
            }
            _windowIds = _windows.Keys.Order().DefaultIfEmpty(0).ToArray();
            return;
        }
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

    private const double Window = 30;
    private readonly (int Stage, int Id)[] _lanes = [];
    private readonly Dictionary<int, Dictionary<(int, int), List<JourneyPart>>> _windows = new();
    private readonly int[] _windowIds = [];
    internal bool Servers { get; }
    internal string Title => Servers ? "Server Gantt chart" : "Patient Gantt chart";
    internal string Guidance => Servers
        ? "Simulation minutes. S0 is the first server. Labels show full visits. Grey indicates idle time. Empty windows omitted."
        : Note;
    private int Groups => (_lanes.Length + PageSize - 1) / PageSize;
    internal int PageCount => Servers ? Groups * _windowIds.Length : (Rows.Length + PageSize - 1) / PageSize;

    internal TimelinePage Page(int index)
    {
        if (PageCount == 0) return new(0, 5, [], "No records");
        if (!Servers)
        {
            int first = index * PageSize;
            var visits = Rows.Skip(first).Take(PageSize).ToArray();
            double scale = 5 * Math.Max(1, Math.Ceiling(visits.Max(r => r.Duration) / 5));
            return new(0, scale, visits.Select(r => new TimelineLane(r.Label, r.Patient.Arrival, r.Parts,
                r.Description, r.Outcome, r.Patient.Exit.HasValue ? r.Duration : null)).ToArray(),
                $"Patients {first + 1}–{first + visits.Length} of {Rows.Length}");
        }

        int window = _windowIds[index / Groups];
        double start = window * Window;
        var lanes = _windows.GetValueOrDefault(window);
        var rows = _lanes.Skip(index % Groups * PageSize).Take(PageSize).Select(key =>
        {
            var parts = lanes?.GetValueOrDefault(key)?.ToArray() ?? [];
            string stage = Legend[key.Stage].Name;
            string details = parts.Length == 0 ? "Idle" : string.Join("   /   ", parts.Select(p => p.Caption));
            return new TimelineLane($"{key.Stage + 1} · S{key.Id}", start, parts, $"{stage}   |   {details}", "Idle", null);
        }).ToArray();
        return new(start, Window, rows, $"{start:F0}–{start + Window:F0} min   ·   {index + 1} of {PageCount}");
    }
}

internal sealed record TimelinePage(double Start, double Scale, TimelineLane[] Rows, string Status);
internal sealed record TimelineLane(string Label, double Origin, JourneyPart[] Parts, string Description,
    string Outcome, double? ExitOffset);
