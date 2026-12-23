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
        report.Line("Times are rounded to whole minutes for display. Calculations use unrounded values.");
        report.Line($"Generated: {result.Patients.Count}    Completed: {result.TotalPatientsServed}    Blocked: {result.NotAdmittedArrivals}");
        report.Line($"Unfinished: {result.Patients.Count(p => !p.Blocked && p.Exit is null)}");
        report.Line($"Mean wait: {result.AverageWaitMinutes:F0} min | System time: {result.AverageSystemTimeMinutes:F0} min");
        report.Line($"Throughput: {result.ThroughputPerMinute:F3} patients/min | Operating time: {result.OperatingTimeMinutes:F0} min");
        report.Heading("Network and configuration");
        if (result.Topology is { } network)
        {
            report.Line($"External arrival: {MinuteDisplay.Calculation(CalculationsTextBuilder.DescribeDistribution(network.EffectiveArrivalDistribution))}; rate {network.ArrivalRate:F4} patients/min.");
            report.Flow(result.StageMetrics.Select(stage => stage.StageName).ToArray(), network.ExitStageIndex, network.ExitProbability, network.BypassStageIndex, network.BypassDestinationIndex, network.BypassProbability);
            if (network.ExitStageIndex >= 0)
                report.Line($"Exit after {network.StageSpecs[network.ExitStageIndex].Name}: probability {network.ExitProbability:F3}");
            if (network.BypassEnabled)
                report.Line($"Bypass {network.StageSpecs[network.BypassStageIndex].Name} to {network.StageSpecs[network.BypassDestinationIndex].Name}: probability {network.BypassProbability:F3}");
            report.Line($"Admission cap per session: {result.DailyCap?.ToString() ?? "Unlimited"}; stage waiting queues: unlimited.");
            foreach (var stage in network.StageSpecs)
                report.Line($"{stage.Name}: {stage.ServerCount} servers; {MinuteDisplay.Calculation(CalculationsTextBuilder.DescribeDistribution(stage.EffectiveServiceDistribution))}; discipline {stage.Discipline}");
            report.Line(result.PriorityWeights.Count > 0
                ? "Priority weights (highest first): " + string.Join(", ", result.PriorityWeights.Select(weight => weight.ToString("G4", CultureInfo.InvariantCulture)))
                : "Priority assignment disabled.");
        }
        report.Heading("Stage performance: simulation observations");
        report.Line("Expected and observed rates in patients/min, times in minutes.");
        report.Columns(new[] { "Stage", "Expected λ", "Observed λ", "μ", "Arrivals", "Served", "Util." },
            result.StageMetrics.Select(stage => new[] { stage.StageName, $"{stage.ArrivalRate:F3}", $"{stage.ObservedArrivalRate:F3}",
                $"{stage.ServiceRate:F3}", $"{stage.ObservedArrivals}", $"{stage.PatientsServed}", $"{stage.StageUtilisation:P1}" }));
        report.Columns(new[] { "Stage", "Mean queue", "Wait (min)", "Service (min)", "Stage time (min)" },
            result.StageMetrics.Select(stage => new[] { stage.StageName, $"{stage.AverageQueueLength:F3}",
                $"{stage.AverageWaitMinutes:F0}", $"{stage.AverageServiceMinutes:F0}", $"{stage.AverageStageTimeMinutes:F0}" }));
        report.Line("Blocking applies at the external admission gate; individual stage waiting queues are unlimited.");
        if (result.StageMetrics.Count > 0)
        {
            var bottleneck = result.StageMetrics.MaxBy(stage => stage.StageUtilisation)!;
            report.Heading("Performance observations");
            report.Line($"Highest observed utilisation: {bottleneck.StageName} ({bottleneck.StageUtilisation:P1}).");
            var longestWait = result.StageMetrics.MaxBy(stage => stage.AverageWaitMinutes)!;
            report.Line($"Longest mean queue wait: {longestWait.StageName} ({longestWait.AverageWaitMinutes:F0} min).");
            report.Line($"Admission gate refused {result.NotAdmittedArrivals} external arrivals (closed window or cap).");
        }
        report.StartChartSection();
        var visuals = new RunVisuals(result);
        foreach (var chart in visuals.Charts()) report.Bars(chart);

        foreach (var stage in result.StageMetrics.Where(stage => stage.QueueLengthSeries.Count > 1))
            report.Series(stage.StageName + ": recorded queue length over time", stage.QueueLengthSeries);
        if (result.PriorityStatistics.Count > 0)
        {
            report.Heading("Priority analysis");
            report.Columns(new[] { "Class", "Arrivals", "Completed", "Blocked", "Interrupt.", "Wait min", "System min", "Max wait" },
                result.PriorityStatistics.Select(priority => new[] { $"{priority.Priority}", $"{priority.Arrivals}", $"{priority.Completed}",
                    $"{priority.Blocked}", $"{priority.Interruptions}", $"{priority.AverageWait:F0}",
                    $"{priority.AverageSystemTime:F0}", $"{priority.MaximumWait:F0}" }));
            var measured = result.PriorityStatistics.Where(priority => priority.Completed > 0).ToArray();
            if (measured.Length > 0)
            {
                var slowest = measured.MaxBy(priority => priority.AverageWait)!;
                report.Line($"Largest measured priority-class mean wait: class {slowest.Priority}, {slowest.AverageWait:F0} min.");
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
                report.Line($"{row.Label.Trim()}: {MinuteDisplay.Calculation(row.Value)}", indent: row.IndentLevel * 8);
        }
        report.Timeline(new JourneyChart(result));
        report.Timeline(new JourneyChart(result, servers: true));
        report.Heading("Team contributions");
        foreach (var (name, role) in RunVisuals.Credits)
            report.Contributor(name, role);
        report.Heading("Patient and event appendix");
        if (!includeAppendix)
            report.Line("Detailed appendix excluded by export choice. Select the full appendix to include all available records.");
        else
        {
            report.Line(RunVisuals.WaitNote);
            report.Columns(visuals.Headers, visuals.Patients(wholeMinutes: true));
            report.Line($"Recorded events: {trace.Count} at the selected detail level.");
            report.Columns(new[] { "Event", "Min", "Type", "Patient", "Stage", "Server", "Queue", "Detail" },
                trace.Select(r => new[] { r.SerialNumber, r.MinuteLabel, r.Type, r.Patient, r.Stage, r.Server, r.Queue, r.Detail }));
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
                "Interruptions" => 1.45f, "Detail" => 3.8f, "Type" => 1.95f, "Outcome" or "Stage" => 1.6f,
                "Server" or "Queue" or "Priority" or "Patient" => 1f,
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
                _paint.Color = SKColor.Parse("#DCE4EA");
                _canvas!.DrawRect(Margin, _y, width, 7, _paint);
                _paint.Color = Green;
                _canvas.DrawRect(Margin, _y, width * (float)Math.Clamp(point.Value / scale, 0, 1), 7, _paint);
                _y += 13;
            }
            Line(chart.Caption);
        }

        public void Timeline(JourneyChart chart)
        {
            const float left = Margin + 56;
            const float width = Width - Margin - left;
            for (int index = 0; index < chart.PageCount; index++)
            {
                var page = chart.Page(index);
                double scale = page.Scale;
                void Header()
                {
                    Heading(chart.Title);
                    Line(chart.Guidance);
                    float x = Margin;
                    foreach (var key in chart.Legend)
                    {
                        _paint.Color = SKColor.Parse(key.Color);
                        _canvas!.DrawRect(x, _y + 4, 9, 9, _paint);
                        SetFont(9, Ink, true);
                        string name = key.Name;
                        while (name.Length > 1 && _paint.MeasureText(name) > 106) name = name[..^1];
                        Draw(name, x + 13, _y + 12, 9, Ink, true);
                        x += 127;
                    }
                    _y += 31;
                    Draw(chart.Servers ? "Stage / ID" : "Patient", Margin, _y, 9, Green, true);
                    for (int t = 0; t <= 5; t++)
                    {
                        string tick = $"{page.Start + scale * t / 5:F0}";
                        Draw(tick, left + width * t / 5 - (t == 5 ? _paint.MeasureText(tick) : 0), _y, 9, Ink, false);
                    }
                    _y += 7;
                }

                Ensure(162);
                Header();
                foreach (var row in page.Rows)
                {
                    var lines = WrapCells(new[] { row.Description }, new[] { width }, false)[0];
                    if (_y + 21 + 11 * lines.Count > Height - Margin)
                    {
                        NewPage();
                        Header();
                    }
                    Draw(row.Label, Margin, _y + 10, 9, Ink, true);
                    _paint.Color = SKColor.Parse("#DCE4EA");
                    _canvas!.DrawRect(left, _y, width, 10, _paint);
                    for (int t = 1; t < 5; t++)
                    {
                        _paint.Color = SKColor.Parse("#BBC9D1");
                        _canvas.DrawRect(left + width * t / 5, _y, .6f, 10, _paint);
                    }
                    foreach (var part in row.Parts)
                    {
                        _paint.Color = SKColor.Parse(part.Color);
                        float start = (float)Math.Max(0, (part.Start - row.Origin) / scale);
                        float end = (float)Math.Min(1, (part.End - row.Origin) / scale);
                        _canvas.DrawRect(left + width * start, _y, width * (end - start), 10, _paint);
                        if (chart.Servers && start > 0 && width * (end - start) > 1)
                        {
                            _paint.Color = SKColors.White;
                            _canvas.DrawRect(left + width * start, _y, .6f, 10, _paint);
                        }
                    }
                    if (row.ExitOffset is double exit)
                    {
                        _paint.Color = Ink;
                        _canvas.DrawRect(left + width * (float)(exit / scale) - 1, _y, 1, 10, _paint);
                    }
                    _y += 13;
                    foreach (var line in lines)
                    {
                        if (_y + 11 > Height - Margin)
                        {
                            NewPage();
                            Header();
                            Draw(row.Label, Margin, _y + 8, 9, Ink, true);
                        }
                        Draw(line, left, _y + 8, 8.5f, Ink, false);
                        _y += 11;
                    }
                    _y += 8;
                }
            }
        }

        public void Series(string title, IReadOnlyList<QueueSample> data)
        {
            Ensure(195);
            Heading(title);
            float x = Margin + 38, y = _y + 95, w = Width - Margin - x - 21;
            double duration = Math.Max(data[^1].Time - data[0].Time, 0.0001);
            int peak = data.Max(point => point.Length);
            int maximum = Math.Max(peak, 1);
            int step = (int)Math.Ceiling(maximum / 4.0);
            int ticks = (int)Math.Ceiling((double)maximum / step);
            float unit = 84f / (step * ticks);
            for (int i = 0; i <= ticks; i++)
            {
                float gy = y - i * step * unit;
                Draw($"{i * step}", Margin, gy + 3, 9, Ink, false);
                _paint.Color = SKColor.Parse("#CFDBE3");
                _canvas!.DrawRect(x, gy, w, .7f, _paint);
            }
            int divisions = Math.Clamp((int)duration, 1, 5);
            for (int i = 0; i <= divisions; i++)
            {
                string label = $"{data[0].Time + duration * i / divisions:F0}";
                SetFont(9, Ink, false);
                Draw(label, x + w * i / divisions - _paint.MeasureText(label) / 2, y + 14, 9, Ink, false);
            }
            _paint.Color = Green;
            _paint.StrokeWidth = 1;
            for (int i = 1; i < data.Count; i++)
            {
                var a = data[i - 1]; var b = data[i];
                float ax = x + (float)((a.Time - data[0].Time) / duration * w);
                float bx = x + (float)((b.Time - data[0].Time) / duration * w);
                float ay = y - unit * a.Length, by = y - unit * b.Length;
                _canvas!.DrawLine(ax, ay, bx, ay, _paint);
                _canvas.DrawLine(bx, ay, bx, by, _paint);
            }
            _y += 120;
            Line($"Elapsed minutes (horizontal) and patients waiting (vertical). Peak queue: {peak}.");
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
            _canvas!.DrawText(text.Replace("—", "-"), x, y, _paint);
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
