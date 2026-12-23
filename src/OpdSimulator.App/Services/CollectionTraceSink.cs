namespace OpdSimulator.App.Services;

using OpdSimulator.Core.Trace;

/// <summary>
/// In-memory <see cref="ITraceSink"/> that renders each event through
/// <see cref="TraceFormatter"/> and keeps at most <see cref="Capacity"/> lines
/// (dropping the oldest) so the results panel can show the run's story without
/// unbounded memory growth on long diagnostic runs (D-104/D-105).
/// </summary>
public sealed class CollectionTraceSink : ITraceSink
{
    private readonly int _capacity;
    private readonly TraceLevel _level;
    /// <inheritdoc/>
    public bool RecordsEvents => _level != TraceLevel.Minimal;

    /// <inheritdoc/>
    public bool RecordsDraws => _level >= TraceLevel.Debug;
    private readonly Queue<TraceEvent> _events = new(1024);
    private readonly List<TraceEvent>? _fullEvents;

    /// <summary>Default maximum number of rendered lines.</summary>
    public const int Capacity = 50_000;

    /// <summary>Creates the sink.</summary>
    /// <param name="level">Trace detail to render; <see cref="TraceLevel.Minimal"/> keeps no lines.</param>
    /// <param name="capacity">Maximum retained line count.</param>
    /// <exception cref="ArgumentOutOfRangeException">If the capacity is less than 1.</exception>
    /// <param name="retainFullTrace">Keep all recorded events for an explicit report appendix.</param>
    public CollectionTraceSink(TraceLevel level = TraceLevel.Standard, int capacity = Capacity, bool retainFullTrace = false)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _level = level;
        _fullEvents = retainFullTrace ? new List<TraceEvent>() : null;
        _capacity = capacity;
    }

    /// <summary>Gets the rendered lines in simulation order, oldest first.</summary>
    public IReadOnlyList<string> Lines => _events.Select(evt => TraceFormatter.Format(evt, _level)!).ToArray();

    /// <summary>
    /// Gets the structured events behind <see cref="Lines"/>, in the same order
    /// (FR-UI-39). The two lists are kept in lock-step, so an event suppressed at
    /// the requested trace level — or aged out by the capacity cap — appears in
    /// neither.
    /// </summary>
    public IReadOnlyList<TraceEvent> Events => _events.ToArray();

    /// <summary>All recorded events, if full appendix retention was requested.</summary>
    public IReadOnlyList<TraceEvent> FullEvents => _fullEvents is not null ? _fullEvents : _events.ToArray();

    /// <inheritdoc/>
    public void Write(TraceEvent evt)
    {
        // Only format the bounded tail when requested. Earlier records
        // remain structured for PDF export without duplicating strings.
        if (!RecordsEvents || (evt.Type == TraceEventType.Rng && !RecordsDraws))
            return;

        _fullEvents?.Add(evt);
        if (_events.Count >= _capacity)
            _events.Dequeue();
        _events.Enqueue(evt);
    }

    /// <inheritdoc/>
    public void Flush()
    {
    }
}