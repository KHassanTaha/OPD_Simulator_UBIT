namespace OpdSimulator.App.Services;

using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Engine;

/// <summary>One point of a stage's busy-server line.</summary>
/// <param name="Time">Display coordinate (or simulation clock on a plain horizon).</param>
/// <param name="BusyServers">Number of servers busy at that point.</param>
public sealed record BusyChartPoint(double Time, int BusyServers)
{
    /// <summary>
    /// A seam between two compressed operating sessions. On the chart it renders
    /// as a NaN break instead of joining one day's line to the next day's.
    /// </summary>
    public bool IsSeam { get; init; }
}

/// <summary>One stage's busy-server line data.</summary>
/// <param name="StageName">Stage name, used for the chart legend entry.</param>
/// <param name="Points">Decimated points, first and last always kept.</param>
public sealed record BusyStageSeries(string StageName, IReadOnlyList<BusyChartPoint> Points)
{
    /// <summary>Stage's position in the run's stage list (palette key).</summary>
    public int StageIndex { get; init; }

    /// <summary>Number of servers configured for this stage at run time.</summary>
    public int ServerCount { get; init; }
}

/// <summary>
/// Pure, engine-independent description of the stage busy-status chart: one
/// step-line per stage showing how many of its servers are busy over time.
/// </summary>
/// <param name="HasSeries">True when at least one stage contributed a point.</param>
/// <param name="Series">Stage lines in stage order.</param>
public sealed record BusyStatusChartData(
    bool HasSeries,
    IReadOnlyList<BusyStageSeries> Series)
{
    /// <summary>An empty card shown before the first run.</summary>
    public static BusyStatusChartData Empty { get; } =
        new(false, Array.Empty<BusyStageSeries>());

    /// <summary>Axis contract shared with the queue chart (null on a plain horizon).</summary>
    public QueueTimeAxis? TimeAxis { get; init; }

    /// <summary>Arrival closing marker for a selected draining session, if any.</summary>
    public double? ArrivalsCloseAt { get; init; }

    /// <summary>Caption for the view actually being drawn.</summary>
    public string CaptionForView { get; init; } = BusyStatusChartService.Caption;

    /// <summary>Axis maximum derived from the shared axis contract.</summary>
    public double? XAxisMaximum => TimeAxis?.Maximum;
}

/// <summary>
/// Turns a finished <see cref="SimulationResult"/> into busy-status line data.
/// Uses the same compressed operating-session axis and min-max decimation as
/// <see cref="QueueLengthChartService"/>, so closed clinic periods are removed
/// from both multi-day charts and both share one visual language.
/// </summary>
public static class BusyStatusChartService
{
    /// <summary>Hard cap on rendered points per stage.</summary>
    public const int MaxPoints = QueueLengthChartService.MaxPoints;

    /// <summary>Stage selector entry that shows every stage.</summary>
    public const string AllStagesLabel = "All stages";

    /// <summary>Caption for a plain-horizon run and the pre-run empty card.</summary>
    public const string Caption =
        "Busy servers per stage sampled after each processed event; each stage's series is downsampled to at most 2000 points.";

    /// <summary>Caption for the compressed all-sessions view.</summary>
    public const string CompressedCaption =
        "Closed nights and days are removed; each label is a session, and the gaps between them are not elapsed time.";

    /// <summary>Caption for a selected session view.</summary>
    public const string SessionCaption =
        "Minutes are measured from the session opening; minutes after the 'arrivals close' marker are drain.";

    /// <summary>Display-only gap between session slots; never a session minute.</summary>
    private const double Gutter = 3.0;

    /// <summary>Session selector entries (all sessions plus each day).</summary>
    public static IReadOnlyList<string> SessionOptions(SimulationResult? result)
        => QueueLengthChartService.SessionOptions(result);

    /// <summary>Stage filter entries: all stages followed by each stage name.</summary>
    public static IReadOnlyList<string> StageOptions(SimulationResult? result)
    {
        if (result is null || result.StageMetrics.Count == 0)
        {
            return Array.Empty<string>();
        }

        var options = new List<string>(result.StageMetrics.Count + 1) { AllStagesLabel };
        foreach (var stage in result.StageMetrics)
        {
            options.Add(stage.StageName);
        }

        return options;
    }

    /// <summary>
    /// Builds the busy-status chart data from a finished run.
    /// </summary>
    /// <param name="result">Completed result, or null for an empty card.</param>
    /// <param name="sessionLabel">A label from <see cref="SessionOptions"/>; null/all = compressed all-sessions view.</param>
    /// <param name="stageLabel">A label from <see cref="StageOptions"/>; null/all = every stage.</param>
    public static BusyStatusChartData Build(
        SimulationResult? result,
        string? sessionLabel = null,
        string? stageLabel = null)
    {
        if (result is null || result.StageMetrics.Count == 0)
        {
            return BusyStatusChartData.Empty;
        }

        var includedStages = Enumerable.Range(0, result.StageMetrics.Count)
            .Where(i => string.IsNullOrEmpty(stageLabel)
                || stageLabel == AllStagesLabel
                || result.StageMetrics[i].StageName == stageLabel)
            .ToArray();
        if (includedStages.Length == 0)
        {
            includedStages = Enumerable.Range(0, result.StageMetrics.Count).ToArray();
        }

        if (result.Sessions.Count == 0)
        {
            return BuildPlainHorizon(result, includedStages);
        }

        var sessions = result.Sessions;
        int sessionCount = sessions.Count;
        double sessionLength = result.SessionLengthMinutes > 0 ? result.SessionLengthMinutes : 0;
        double[] starts = sessions
            .Select(s => s.BlockIndex * ClinicCalendar.MinutesPerDay)
            .ToArray();

        var buckets = new List<BusySample>[includedStages.Length][];
        var widths = Enumerable.Repeat(sessionLength, sessionCount).ToArray();
        for (int s = 0; s < includedStages.Length; s++)
        {
            buckets[s] = new List<BusySample>[sessionCount];
            for (int i = 0; i < sessionCount; i++)
            {
                buckets[s][i] = new List<BusySample>();
            }

            foreach (var sample in result.StageMetrics[includedStages[s]].BusyServersSeries)
            {
                int i = SessionIndexAt(sample.Time, starts);
                buckets[s][i].Add(sample);
                widths[i] = Math.Max(widths[i], sample.Time - starts[i]);
            }
        }

        var segments = new List<QueueAxisSegment>(sessionCount);
        double cursor = 0;
        for (int i = 0; i < sessionCount; i++)
        {
            segments.Add(new QueueAxisSegment(
                cursor, cursor + widths[i], sessions[i].Ordinal,
                QueueLengthChartService.SessionLabel(sessions[i])));
            cursor += widths[i] + Gutter;
        }

        var selected = FindSession(result, sessionLabel);
        int selectedIndex = -1;
        for (int i = 0; i < sessionCount; i++)
        {
            if (selected is { } chosen && sessions[i].Ordinal == chosen.Ordinal)
            {
                selectedIndex = i;
                break;
            }
        }

        bool compressed = selected is null;
        int budget = Math.Max(2, (MaxPoints - (sessionCount - 1)) / sessionCount);
        var series = new List<BusyStageSeries>();
        int pointCount = 0;
        for (int s = 0; s < includedStages.Length; s++)
        {
            int stageIndex = includedStages[s];
            var points = compressed
                ? MapCompressed(buckets[s], segments, widths, starts, budget)
                : MapSelected(buckets[s][selectedIndex], starts[selectedIndex]);
            series.Add(new BusyStageSeries(
                result.StageMetrics[stageIndex].StageName,
                points)
            {
                StageIndex = stageIndex,
                ServerCount = result.StageMetrics[stageIndex].ServerCount,
            });
            pointCount += points.Count;
        }

        bool hasSeries = pointCount > 0 || (selected is not null && series.Count > 0);
        var axis = compressed
            ? new QueueTimeAxis(0, segments[^1].End, true, segments)
            : new QueueTimeAxis(0, widths[selectedIndex], false, Array.Empty<QueueAxisSegment>());
        double? arrivalsClose = !compressed && widths[selectedIndex] > sessionLength
            ? sessionLength
            : null;

        return new BusyStatusChartData(hasSeries, series)
        {
            TimeAxis = axis,
            ArrivalsCloseAt = arrivalsClose,
            CaptionForView = compressed ? CompressedCaption : SessionCaption,
        };
    }

    private static BusyStatusChartData BuildPlainHorizon(
        SimulationResult result,
        int[] includedStages)
    {
        var series = new List<BusyStageSeries>();
        int pointCount = 0;
        foreach (int stageIndex in includedStages)
        {
            var stage = result.StageMetrics[stageIndex];
            var points = Decimate(stage.BusyServersSeries)
                .Select(sample => new BusyChartPoint(sample.Time, sample.BusyServers))
                .ToList();
            series.Add(new BusyStageSeries(stage.StageName, points)
            {
                StageIndex = stageIndex,
                ServerCount = stage.ServerCount,
            });
            pointCount += points.Count;
        }

        return new BusyStatusChartData(pointCount > 0 || series.Count > 0, series);
    }

    private static IReadOnlyList<BusyChartPoint> MapCompressed(
        List<BusySample>[] buckets,
        IReadOnlyList<QueueAxisSegment> segments,
        double[] widths,
        double[] starts,
        int budget)
    {
        var points = new List<BusyChartPoint>();
        for (int i = 0; i < buckets.Length; i++)
        {
            foreach (var sample in Decimate(buckets[i], budget))
            {
                points.Add(new BusyChartPoint(
                    segments[i].Start + (sample.Time - starts[i]), sample.BusyServers));
            }

            if (i < buckets.Length - 1)
            {
                points.Add(new BusyChartPoint(segments[i].End + Gutter / 2, 0) { IsSeam = true });
            }
        }

        return points;
    }

    private static IReadOnlyList<BusyChartPoint> MapSelected(
        List<BusySample> bucket,
        double sessionStart) =>
        Decimate(bucket, MaxPoints)
            .Select(sample => new BusyChartPoint(sample.Time - sessionStart, sample.BusyServers))
            .ToList();

    private static int SessionIndexAt(double time, IReadOnlyList<double> starts)
    {
        int index = 0;
        for (int i = 1; i < starts.Count; i++)
        {
            if (time >= starts[i])
            {
                index = i;
            }
            else
            {
                break;
            }
        }

        return index;
    }

    private static ClinicSession? FindSession(SimulationResult result, string? sessionLabel)
    {
        if (string.IsNullOrEmpty(sessionLabel) || sessionLabel == QueueLengthChartService.AllSessionsLabel)
        {
            return null;
        }

        foreach (var session in result.Sessions)
        {
            if (QueueLengthChartService.SessionLabel(session) == sessionLabel)
            {
                return session;
            }
        }

        return null;
    }

    private static IReadOnlyList<BusySample> Decimate(
        IReadOnlyList<BusySample> samples,
        int maxPoints = MaxPoints)
    {
        if (samples.Count <= maxPoints)
        {
            return samples;
        }

        var asQueue = new List<QueueSample>(samples.Count);
        foreach (var sample in samples)
        {
            asQueue.Add(new QueueSample(sample.Time, sample.BusyServers));
        }

        return QueueLengthChartService.Decimate(asQueue, maxPoints)
            .Select(sample => new BusySample(sample.Time, sample.Length))
            .ToList();
    }
}
