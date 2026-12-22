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
        report.Bars("Server utilisation (%)", result.StageMetrics.Select(stage => (stage.StageName, 100 * stage.StageUtilisation)).ToArray());
        report.Bars("Average waiting time (min)", result.StageMetrics.Select(stage => (stage.StageName, stage.AverageWaitMinutes)).ToArray());
        report.Bars("Average queue length (patients)", result.StageMetrics.Select(stage => (stage.StageName, stage.AverageQueueLength)).ToArray());
        report.Bars("Patients served by stage", result.StageMetrics.Select(stage => (stage.StageName, (double)stage.PatientsServed)).ToArray());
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
            report.Bars("Priority-wise mean wait (min)", result.PriorityStatistics.Select(priority => ($"Priority {priority.Priority}", priority.AverageWait)).ToArray());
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
        report.Heading("Patient and event appendix");
        if (!includeAppendix)
            report.Line("Detailed appendix excluded by export choice. Select the full appendix to include all available records.");
        else
        {
            report.TableHeader("Patient | Priority | Arrival (min) | Exit (min) | Wait (min) | Interruptions | Outcome");
            foreach (var patient in result.Patients)
                report.Line($"{patient.PatientId} | {patient.Priority} | {patient.Arrival:F3} | {patient.Exit?.ToString("F3") ?? "—"} | {patient.Wait:F3} | {patient.Interruptions} | {(patient.Blocked ? "Blocked" : patient.Exit.HasValue ? "Completed" : "Unfinished")}");
            report.EndTable();
            report.Line($"Recorded events included: {trace.Count} (detail follows the run's selected trace level).");
            report.TableHeader("Event | Time (min) | Type | Patient | Stage | Server | Queue | Detail");
            foreach (var row in trace)
                report.Line($"{row.SerialNumber} | {row.Time} | {row.Type} | {row.Patient} | {row.Stage} | {row.Server} | {row.Queue} | {row.Detail}");
            report.EndTable();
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
        private string? _tableHeader;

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
            if (_tableHeader is not null)
                Line(_tableHeader, bold: true);
        }

        private void Ensure(float height)
        {
            if (_canvas is null || _y + height > Height - Margin)
                NewPage();
        }

        public void Heading(string text)
        {
            Ensure(44);
            _y += 11;
            Draw(text, Margin, _y + 15, 15, Green, true);
            _y += 27;
        }

        public void Columns(string[] headings, IEnumerable<string[]> records)
        {
            Ensure(48);
            RenderColumns(headings, true);
            foreach (var record in records)
            {
                if (_y + 34 > Height - Margin)
                {
                    NewPage();
                    RenderColumns(headings, true);
                }
                RenderColumns(record, false);
            }
            _y += 10;
        }

        private void RenderColumns(string[] values, bool header)
        {
            float cellWidth = (Width - 2 * Margin) / values.Length;
            SetFont(9, Ink, header);
            // Cell wrapping is measured using the same typeface as the PDF text.
            var cells = values.Select(value =>
            {
                var lines = new List<string>();
                string remaining = value;
                while (remaining.Length > 0)
                {
                    int count = remaining.Length;
                    while (count > 1 && _paint.MeasureText(remaining[..count]) > cellWidth - 8)
                        count--;
                    lines.Add(remaining[..count]);
                    remaining = remaining[count..];
                }
                return lines;
            }).ToArray();
            float height = 10 + Math.Max(1, cells.Max(lines => lines.Count)) * 12;
            Ensure(height);
            if (header)
            {
                _paint.Color = SKColor.Parse("#E3F5EA");
                _canvas!.DrawRect(Margin, _y, Width - 2 * Margin, height, _paint);
            }
            for (int column = 0; column < cells.Length; column++)
                for (int line = 0; line < cells[column].Count; line++)
                    Draw(cells[column][line], Margin + column * cellWidth + 4,
                        _y + 13 + line * 12, 9, Ink, header);
            _paint.Color = SKColor.Parse("#D5E1E4");
            _canvas!.DrawLine(Margin, _y + height, Width - Margin, _y + height, _paint);
            _y += height;
        }

        public void TableHeader(string header)
        {
            _tableHeader = null;
            Heading("Records");
            _tableHeader = header;
            Line(header, bold: true);
        }

        public void EndTable() => _tableHeader = null;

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
            Ensure(130);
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

        public void Bars(string title, IReadOnlyList<(string Label, double Value)> data)
        {
            if (data.Count == 0) return;
            Ensure(72);
            Heading(title);
            double max = Math.Max(data.Max(point => point.Value), 0.0001);
            foreach (var point in data)
            {
                Ensure(35);
                Line($"{point.Label}: {point.Value:F3}");
                _paint.Color = Green;
                _canvas!.DrawRect(Margin, _y, (float)(point.Value / max * (Width - 2 * Margin)), 7, _paint);
                _y += 14;
            }
        }

        public void Series(string title, IReadOnlyList<QueueSample> data)
        {
            Ensure(122);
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
