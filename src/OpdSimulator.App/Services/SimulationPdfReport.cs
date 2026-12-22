using System.Globalization;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Engine;
using SkiaSharp;

namespace OpdSimulator.App.Services;

/// <summary>Writes a paginated A4 report using the completed run and shared calculation rows.</summary>
public static class SimulationPdfReport
{
    /// <summary>Exports selectable text, vector charts and an explicitly selected full appendix.</summary>
    /// <param name="output">Writable destination stream.</param>
    /// <param name="result">Completed simulation result being viewed.</param>
    /// <param name="calculations">Calculation rows for the same result.</param>
    /// <param name="trace">Available structured trace rows at the selected detail level.</param>
    /// <param name="includeAppendix">Whether to include all supplied patient and event records.</param>
    public static void Write(Stream output, SimulationResult result, IReadOnlyList<CalculationRow> calculations,
        IReadOnlyList<TraceRow> trace, bool includeAppendix)
    {
        using var report = new ReportWriter(output);
        report.Heading("OPD Clinic Queue Simulator");
        report.Line("Simulation report | " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture));
        report.Line($"Run {result.RunId} | Seed {result.Seed}");
        report.Line($"Connected discrete-event network | {result.StageMetrics.Count} stages");
        report.Heading("Executive summary");
        report.Line($"Generated: {result.Patients.Count}    Completed: {result.TotalPatientsServed}    Blocked: {result.NotAdmittedArrivals}");
        report.Line($"Unfinished: {result.Patients.Count(p => !p.Blocked && p.Exit is null)}");
        report.Line($"Mean wait: {result.AverageWaitMinutes:F3} min | System time: {result.AverageSystemTimeMinutes:F3} min");
        report.Line($"Throughput: {result.ThroughputPerMinute:F3} patients/min | Operating time: {result.OperatingTimeMinutes:F3} min");
        report.Heading("Network and configuration");
        if (result.Topology is { } network)
        {
            report.Line($"External arrival: {CalculationsTextBuilder.DescribeDistribution(network.EffectiveArrivalDistribution)}; rate {network.ArrivalRate:F4} patients/min.");
            report.Flow(result.StageMetrics.Select(stage => stage.StageName).ToArray(), network.ExitStageIndex, network.ExitProbability, network.BypassStageIndex, network.BypassDestinationIndex, network.BypassProbability);
            if (network.ExitStageIndex >= 0)
                report.Line($"Exit after {network.StageSpecs[network.ExitStageIndex].Name}: probability {network.ExitProbability:F3}");
            if (network.BypassEnabled)
                report.Line($"Bypass {network.StageSpecs[network.BypassStageIndex].Name} to {network.StageSpecs[network.BypassDestinationIndex].Name}: probability {network.BypassProbability:F3}");
            report.Line($"Admission cap per session: {result.DailyCap?.ToString() ?? "Unlimited"}; stage waiting queues: unlimited.");
            foreach (var stage in network.StageSpecs)
                report.Line($"{stage.Name}: {stage.ServerCount} servers; {CalculationsTextBuilder.DescribeDistribution(stage.EffectiveServiceDistribution)}; discipline {stage.Discipline}");
            report.Line(result.PriorityWeights.Count > 0
                ? "Priority weights (highest first): " + string.Join(", ", result.PriorityWeights.Select(weight => weight.ToString("G4", CultureInfo.InvariantCulture)))
                : "Priority assignment disabled.");
        }
        report.Heading("Stage performance — simulation observations");
        report.Line("Expected and observed rates in patients/min, times in minutes.");
        report.Columns(new[] { "Stage", "Expected λ", "Observed λ", "μ", "Arrivals", "Served", "Util." },
            result.StageMetrics.Select(stage => new[] { stage.StageName, $"{stage.ArrivalRate:F3}", $"{stage.ObservedArrivalRate:F3}",
                $"{stage.ServiceRate:F3}", $"{stage.ObservedArrivals}", $"{stage.PatientsServed}", $"{stage.StageUtilisation:P1}" }));
        report.Columns(new[] { "Stage", "Mean queue", "Wait (min)", "Service (min)", "Stage time (min)" },
            result.StageMetrics.Select(stage => new[] { stage.StageName, $"{stage.AverageQueueLength:F3}",
                $"{stage.AverageWaitMinutes:F3}", $"{stage.AverageServiceMinutes:F3}", $"{stage.AverageStageTimeMinutes:F3}" }));
        report.Line("Blocking applies at the external admission gate; individual stage waiting queues are unlimited.");
        if (result.StageMetrics.Count > 0)
        {
            var bottleneck = result.StageMetrics.MaxBy(stage => stage.StageUtilisation)!;
            report.Heading("Performance observations");
            report.Line($"Highest observed utilisation: {bottleneck.StageName} ({bottleneck.StageUtilisation:P1}).");
            var longestWait = result.StageMetrics.MaxBy(stage => stage.AverageWaitMinutes)!;
            report.Line($"Longest mean queue wait: {longestWait.StageName} ({longestWait.AverageWaitMinutes:F3} min).");
            report.Line($"Admission gate refused {result.NotAdmittedArrivals} external arrivals (closed window or cap).");
        }
        report.StartChartSection();
        var visuals = new RunVisuals(result);
        foreach (var chart in visuals.Charts()) report.Bars(chart);
        report.Timeline(visuals);
        foreach (var stage in result.StageMetrics.Where(stage => stage.QueueLengthSeries.Count > 1))
            report.Series(stage.StageName + " — recorded queue length over time", stage.QueueLengthSeries);
        if (result.PriorityStatistics.Count > 0)
        {
            report.Heading("Priority analysis");
            report.Columns(new[] { "Class", "Arrivals", "Completed", "Blocked", "Interrupt.", "Wait min", "System min", "Max wait" },
                result.PriorityStatistics.Select(priority => new[] { $"{priority.Priority}", $"{priority.Arrivals}", $"{priority.Completed}",
                    $"{priority.Blocked}", $"{priority.Interruptions}", $"{priority.AverageWait:F3}",
                    $"{priority.AverageSystemTime:F3}", $"{priority.MaximumWait:F3}" }));
            var measured = result.PriorityStatistics.Where(priority => priority.Completed > 0).ToArray();
            if (measured.Length > 0)
            {
                var slowest = measured.MaxBy(priority => priority.AverageWait)!;
                report.Line($"Largest measured priority-class mean wait: class {slowest.Priority}, {slowest.AverageWait:F3} min.");
            }
            else
                report.Line("No priority class completed service; class time averages are not applicable.");
            if (measured.Length > 0)
                report.Bars(new RunChart("Priority-wise mean wait (min)", "Only completed patients contribute. Higher bars indicate longer delays.",
                    measured.Select(p => ($"Priority {p.Priority}", p.AverageWait)).ToArray()));
        }
        report.Heading("Mathematical calculations");
        report.Line("Expected rates and stability are analytical inputs. The remaining results are observed statistics of this run.");
        foreach (var row in calculations)
        {
            if (row.Kind == CalculationRowKind.Section)
                report.Heading(row.Label);
            else
                report.Line($"{row.Label.Trim()} — {row.Value}", indent: row.IndentLevel * 8);
        }
        report.Heading("Team contributions");
        foreach (var (name, role) in RunVisuals.Credits)
            report.Contributor(name, role);
        report.Heading("Patient and event appendix");
        if (!includeAppendix)
            report.Line("Detailed appendix excluded by export choice. Select the full appendix to include all available records.");
        else
        {
            report.Line(RunVisuals.WaitNote);
            report.Columns(visuals.Headers, visuals.Patients());
            report.Line($"Recorded events: {trace.Count} at the selected detail level.");
            report.Columns(new[] { "Event", "Min", "Type", "Patient", "Stage", "Server", "Queue", "Detail" },
                trace.Select(r => new[] { r.SerialNumber, r.Time, r.Type, r.Patient, r.Stage, r.Server, r.Queue, r.Detail }));
        }
    }

    private sealed class ReportWriter : IDisposable
    {
        private const float Width = 595.28f, Height = 841.89f, Margin = 42;
        private static readonly SKColor Ink = SKColor.Parse("#142536");
        private static readonly SKColor Green = SKColor.Parse("#1B7A4C");
        private readonly SKDocument _document;
        private readonly SKPaint _paint = new() { IsAntialias = true };
        private readonly SKTypeface _regular = SKTypeface.FromFamilyName("Arial");
        private readonly SKTypeface _bold = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        private SKCanvas? _canvas;
        private float _y;
        private int _page;


        public ReportWriter(Stream output) => _document = SKDocument.CreatePdf(output)
            ?? throw new InvalidOperationException("Could not create PDF document.");

        private void NewPage()
        {
            if (_canvas is not null)
                _document.EndPage();
            _canvas = _document.BeginPage(Width, Height);
            _page++;
            _y = Margin;
            Draw("OPD SIMULATION  •  RUN REPORT", Margin, 28, 9, Green, true);
            Draw($"Page {_page}", Width - 86, Height - 22, 9, Ink, false);
            _paint.Color = Green;
            _canvas.DrawRect(Margin, 33, Width - 2 * Margin, 1, _paint);
        }

        private void Ensure(float height)
        {
            if (_canvas is null || _y + height > Height - Margin)
                NewPage();
        }

        public void Heading(string text)
        {
            Ensure(76);
            _y += 11;
            Draw(text, Margin, _y + 15, 15, Green, true);
            _y += 27;
        }

        public void Columns(string[] headings, IEnumerable<string[]> records)
        {
            var weights = headings.Select(h => h switch
            {
                "Interruptions" => 1.45f, "Detail" => 3f, "Type" or "Outcome" or "Stage" => 1.6f,
                "Server" or "Queue" or "Priority" or "Patient" => .9f,
                _ => 1.1f
            }).ToArray();
            float[] widths = weights.Select(w => w * (Width - 2 * Margin) / weights.Sum()).ToArray();
            var header = WrapCells(headings, widths, true);
            bool first = true;
            foreach (var record in records)
            {
                var cells = WrapCells(record, widths, false);
                int offset = 0;
                int lines = cells.Max(c => c.Count);
                do
                {
                    int count = Math.Min(lines - offset, 48);
                    if (first || _y + 8 + count * 11 > Height - Margin)
                    {
                        Ensure(16 + (header.Max(c => c.Count) + count) * 11);
                        Render(header, widths, true, 0, header.Max(c => c.Count));
                        first = false;
                    }
                    Render(cells, widths, false, offset, count);
                    offset += count;
                } while (offset < lines);
            }
            if (first) Line("No records.");
            _y += 7;
        }

        private List<string>[] WrapCells(string[] values, float[] widths, bool bold)
        {
            SetFont(8.5f, Ink, bold);
            return values.Select((value, col) =>
            {
                var lines = new List<string>();
                foreach (string part in (value ?? "").Replace("\r", "").Split('\n'))
                {
                    string rest = part;
                    while (_paint.MeasureText(rest) > widths[col] - 8 && rest.Length > 1)
                    {
                        int n = 1;
                        while (n < rest.Length && _paint.MeasureText(rest[..(n + 1)]) <= widths[col] - 8) n++;
                        int split = rest[..n].LastIndexOf(' ');
                        if (split > 0) n = split;
                        lines.Add(rest[..n]);
                        rest = rest[n..].TrimStart();
                    }
                    lines.Add(rest);
                }
                return lines;
            }).ToArray();
        }

        private void Render(List<string>[] cells, float[] widths, bool header, int offset, int count)
        {
            float x = Margin, height = 8 + 11 * count;
            for (int i = 0; i < cells.Length; i++)
            {
                float width = widths[i];
                if (header)
                {
                    _paint.Color = Green;
                    _canvas!.DrawRect(x, _y, width, height, _paint);
                }
                _paint.Color = SKColor.Parse("#AABDC3");
                _paint.Style = SKPaintStyle.Stroke;
                _paint.StrokeWidth = .6f;
                _canvas!.DrawRect(x, _y, width, height, _paint);
                _paint.Style = SKPaintStyle.Fill;
                for (int j = 0; j < count && offset + j < cells[i].Count; j++)
                {
                    string text = cells[i][offset + j];
                    SetFont(8.5f, Ink, header);
                    bool number = !header && double.TryParse(text.TrimEnd('*', '%'), out _);
                    float left = number ? width - 4 - _paint.MeasureText(text) : 4;
                    Draw(text, x + left, _y + 12 + 11 * j, 8.5f, header ? SKColors.White : Ink, header);
                }
                x += width;
            }
            _y += height;
        }

        public void Contributor(string name, string role)
        {
            Ensure(50);
            _y += 5;
            Line(name, true);
            Line(role, indent: 10);
        }

        public void Line(string text, bool bold = false, int indent = 0)
        {
            foreach (string paragraph in text.Replace("\r", "").Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    SetFont(10, Ink, bold);
                    if (_paint.MeasureText(next) > Width - 2 * Margin - indent && line.Length > 0)
                    {
                        PrintLine(line, bold, indent);
                        line = word;
                    }
                    else
                        line = next;
                    while (_paint.MeasureText(line) > Width - 2 * Margin - indent && line.Length > 1)
                    {
                        int count = line.Length - 1;
                        while (_paint.MeasureText(line[..count]) > Width - 2 * Margin - indent && count > 1)
                            count--;
                        PrintLine(line[..count], bold, indent);
                        line = line[count..];
                    }
                }
                PrintLine(line, bold, indent);
            }
        }

        private void PrintLine(string line, bool bold, int indent)
        {
            Ensure(15);
            Draw(line, Margin + indent, _y + 11, 10, Ink, bold);
            _y += 15;
        }

        public void Flow(IReadOnlyList<string> stages, int exitIndex, double exitProbability,
            int skippedIndex, int destinationIndex, double bypassProbability)
        {
            Ensure(140);
            // Reserve space for the labelled alternate routes above and below the main flow.
            _y += 22;
            float step = (Width - 2 * Margin) / (stages.Count + 2);
            var labels = new[] { "Arrival" }.Concat(stages).Append("Exit").ToArray();
            for (int index = 0; index < labels.Length; index++)
            {
                float x = Margin + step * index;
                _paint.Color = SKColor.Parse("#E3F5EA");
                _canvas!.DrawRect(x, _y, step - 12, 34, _paint);
                SetFont(10, Ink, true);
                string label = labels[index];
                if (_paint.MeasureText(label) > step - 18)
                    label = index > 0 && index <= stages.Count ? $"Stage {index}" : label;
                Draw(label, x + 4, _y + 21, 10, Ink, true);
                if (index < labels.Length - 1)
                    Draw("→", x + step - 11, _y + 21, 10, Green, true);
            }
            float Center(int index) => Margin + step * index + (step - 12) / 2;
            if (bypassProbability > 0)
            {
                _paint.Color = Green;
                _canvas!.DrawLine(Center(skippedIndex), _y, Center(skippedIndex), _y - 10, _paint);
                _canvas.DrawLine(Center(skippedIndex), _y - 10, Center(destinationIndex + 1), _y - 10, _paint);
                _canvas.DrawLine(Center(destinationIndex + 1), _y - 10, Center(destinationIndex + 1), _y, _paint);
                Draw($"Bypass {bypassProbability:F2}", Center(skippedIndex) + 3, _y - 13, 9, Green, true);
            }
            if (exitIndex >= 0 && exitProbability > 0)
            {
                _paint.Color = Green;
                _canvas!.DrawLine(Center(exitIndex + 1), _y + 34, Center(exitIndex + 1), _y + 48, _paint);
                _canvas.DrawLine(Center(exitIndex + 1), _y + 48, Center(stages.Count + 1), _y + 48, _paint);
                _canvas.DrawLine(Center(stages.Count + 1), _y + 48, Center(stages.Count + 1), _y + 34, _paint);
                Draw($"Early exit {exitProbability:F2}", Center(exitIndex + 1) + 3, _y + 60, 9, Green, true);
            }
            _y += 69;
            for (int index = 0; index < stages.Count; index++)
                Line($"Stage {index + 1}: {stages[index]}");
        }

        public void StartChartSection()
        {
            Ensure(100);
            Heading("Charts");
        }

        public void Bars(RunChart chart)
        {
            Ensure(62 + 28 * chart.Points.Length);
            Heading(chart.Title);
            float width = Width - 2 * Margin;
            double scale = chart.Scale;
            foreach (var point in chart.Points)
            {
                Ensure(42);
                Line($"{point.Name}   {chart.Format(point.Value)}");
                _paint.Color = SKColor.Parse("#E3E9ED");
                _canvas!.DrawRect(Margin, _y, width, 7, _paint);
                _paint.Color = Green;
                _canvas.DrawRect(Margin, _y, width * (float)Math.Clamp(point.Value / scale, 0, 1), 7, _paint);
                _y += 13;
            }
            Line(chart.Caption);
        }

        public void Timeline(RunVisuals visuals)
        {
            double duration = visuals.Duration;
            if (duration <= 0) return;
            Ensure(118);
            Heading($"Service Gantt   /   0 to {duration:F2} min");
            float width = Width - 2 * Margin;
            foreach (var (label, parts) in visuals.Lanes())
            {
                Ensure(42);
                Line(label);
                _paint.Color = SKColor.Parse("#E3E9ED");
                _canvas!.DrawRect(Margin, _y, width, 13, _paint);
                int index = 0;
                foreach (var part in parts)
                {
                    float x = Margin + width * (float)(part.Start / duration);
                    float w = width * (float)((part.End - part.Start) / duration);
                    _paint.Color = index++ % 2 == 0 ? Green : SKColor.Parse("#306996");
                    _canvas.DrawRect(x, _y, w, 13, _paint);
                    string id = $"P{part.Patient}";
                    SetFont(8, SKColors.White, false);
                    if (_paint.MeasureText(id) + 4 < w) Draw(id, x + 2, _y + 10, 8, SKColors.White, false);
                }
                _y += 18;
            }
            Line(RunVisuals.TimelineNote);
        }

        public void Series(string title, IReadOnlyList<QueueSample> data)
        {
            Ensure(155);
            Heading(title);
            float x = Margin, y = _y + 65, w = Width - 2 * Margin;
            double duration = Math.Max(data[^1].Time - data[0].Time, 0.0001);
            int maximum = Math.Max(data.Max(point => point.Length), 1);
            _paint.Color = Green;
            _paint.StrokeWidth = 1;
            for (int i = 1; i < data.Count; i++)
            {
                var a = data[i - 1]; var b = data[i];
                float ax = x + (float)((a.Time - data[0].Time) / duration * w);
                float bx = x + (float)((b.Time - data[0].Time) / duration * w);
                float ay = y - 60f * a.Length / maximum, by = y - 60f * b.Length / maximum;
                _canvas!.DrawLine(ax, ay, bx, ay, _paint);
                _canvas.DrawLine(bx, ay, bx, by, _paint);
            }
            _y += 70;
            Line($"Time {data[0].Time:F2}–{data[^1].Time:F2} min; maximum scale {maximum} patients.");
            Line("Higher steps mean more patients waiting. Wider steps indicate longer periods at that level.");
        }

        private void SetFont(float size, SKColor color, bool bold)
        {
            _paint.TextSize = size;
            _paint.Color = color;
            _paint.Typeface = bold ? _bold : _regular;
        }

        private void Draw(string text, float x, float y, float size, SKColor color, bool bold)
        {
            SetFont(size, color, bold);
            _canvas!.DrawText(text, x, y, _paint);
        }

        public void Dispose()
        {
            if (_canvas is not null) _document.EndPage();
            _document.Close();
            _document.Dispose();
            _paint.Dispose();
            _regular.Dispose();
            _bold.Dispose();
        }
    }
}
