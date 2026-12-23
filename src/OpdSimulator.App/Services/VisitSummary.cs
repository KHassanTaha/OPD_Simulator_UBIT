namespace OpdSimulator.App.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpdSimulator.App.Models;
using OpdSimulator.Data.Preprocess;

/// <summary>Observed visit durations, independent of simulation staffing and admission controls.</summary>
internal sealed record VisitSummary(int Count, double Wait, double Service, string Working)
{
    private static readonly string[] Stages = { "reception", "screening", "doctor" };

    internal static VisitSummary From(DataBindingResult data)
    {
        int count = 0;
        double wait = 0, service = 0;
        foreach (var row in data.DataSet!.Rows)
        {
            if (!TryVisit(row, out double delay, out double work)) continue;
            count++;
            wait += delay;
            service += work;
        }

        var text = new StringBuilder();
        var gaps = data.InterArrivalMinutes;
        if (gaps.Count > 0 && data.FittedArrivalRate is > 0 and < double.PositiveInfinity)
        {
            text.AppendLine("1. Subtract each previous arrival from the next within the same session. Skip overnight gaps.");
            text.AppendLine($"2. Add the gaps (min): {Addition(gaps)}");
            text.AppendLine($"3. Mean gap = {gaps.Sum():0.####} ÷ {gaps.Count} = {gaps.Average():0.####} min");
            text.AppendLine($"4. MLE λ = 1 ÷ {gaps.Average():0.####} = {data.FittedArrivalRate:0.####} patients/min");
        }
        else text.AppendLine("A positive mean gap is needed for the MLE rate.");

        text.AppendLine("Window λ = arrivals ÷ operating minutes. See Arrival rate for the selected window. All calculations use unrounded values.");
        if (count > 0)
        {
            text.AppendLine("For each visit, add service end − start at every visited stage. Wait = final departure − arrival − service.");
            text.AppendLine($"Mean wait = {wait:0.###} ÷ {count} = {wait/count:0.###} min");
            text.AppendLine($"Mean service = {service:0.###} ÷ {count} = {service/count:0.###} min");
            text.AppendLine($"Mean system time = ({wait:0.###} + {service:0.###}) ÷ {count} = {(wait+service)/count:0.###} min");
        }
        foreach (var (stage, times) in data.ServiceMinutesByStage)
        {
            if (times.Count == 0 || times.Sum() <= 0) continue;
            text.AppendLine($"{stage} service (min): {Addition(times)}");
            text.AppendLine($"Mean = {times.Sum():0.###} ÷ {times.Count} = {times.Average():0.####} min.  μ = 1 ÷ mean = {1/times.Average():0.####} patients/min");
        }
        if (data.ScreenedPatients > 0 && data.FittedExitProbability.HasValue)
            text.AppendLine($"Exit after screening = screening exits ÷ screened = {data.ScreeningExits} ÷ {data.ScreenedPatients} = {data.FittedExitProbability:P1}");
        return new(count, wait, service, text.ToString().TrimEnd());
    }

    private static string Addition(IReadOnlyList<double> values) =>
        string.Join(" + ", values.Take(5).Select(x => x.ToString("0.####"))) +
        (values.Count > 5 ? $" + … ({values.Count} values)" : "") + $" = {values.Sum():0.####}";

    private static bool TryVisit(IReadOnlyDictionary<string,string> row, out double wait, out double service)
    {
        wait = service = 0;
        if (!row.TryGetValue("arrival_time", out var clock) || !TimeParser.TryParse(clock, out var arrival)
            || !row.TryGetValue("departure_stage", out var exit)) return false;
        double last = arrival;
        string? final = null;
        foreach (string stage in Stages)
        {
            row.TryGetValue(stage + "_start", out var start);
            row.TryGetValue(stage + "_end", out var end);
            if (string.IsNullOrWhiteSpace(start) && string.IsNullOrWhiteSpace(end)) continue;
            if (!TimeParser.TryParse(start ?? "", out var from) || !TimeParser.TryParse(end ?? "", out var to)
                || from < last || to < from) return false;
            wait += from - last;
            service += to - from;
            last = to;
            final = stage;
        }
        return string.Equals(final, exit.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
