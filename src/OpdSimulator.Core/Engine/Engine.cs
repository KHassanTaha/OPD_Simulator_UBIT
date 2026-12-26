namespace OpdSimulator.Core.Engine;

using System.Globalization;
using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Events;
using OpdSimulator.Core.Patients;
using OpdSimulator.Core.Queues;
using OpdSimulator.Core.Servers;
using OpdSimulator.Core.Stages;
using OpdSimulator.Core.Trace;
using Serilog;

/// <summary>
/// Discrete-event simulation engine for the single-stage M/M/c queue and the
/// three-stage serial OPD network.
/// </summary>
/// <remarks>
/// <para>
/// Loop (CONTEXT §4.3): seed → schedule first arrival at t=0 → repeatedly pop
/// the earliest event from the <see cref="FEL"/>, advance the clock to its
/// time, and handle it. New arrivals are scheduled only while their time is
/// strictly inside the arrival window <c>[0, horizon)</c> (FR-SIM-5); services
/// already in progress continue past the horizon to completion (FR-SIM-6).
/// The run ends when the FEL drains (kickoff clarification: "stop when
/// clock ≥ horizon AND FEL empty").
/// </para>
/// <para>
/// Determinism: <see cref="IRandomSource.SetSeed"/> is called before the loop,
/// so the exact same seed reproduces the exact same event sequence (NFR-4).
/// Every event is logged at Debug level with time, type, patient id, queue
/// lengths, server status and the RNG draws it consumed (FR-VAL-4).
/// </para>
/// <para>
/// The engine is N-stage generic (D-006): <see cref="Run(NetworkTopology, int, double)"/>
/// executes any ordered <see cref="NetworkTopology"/>, where a stage at index
/// <c>i</c> completes via the <c>(i+1)</c>-th <see cref="EventType"/>
/// (ReceptionEnd = 1, ScreeningEnd = 2, DoctorEnd = 3). A service completion
/// either routes the patient to the next stage or, at the exit stage with
/// probability <c>p_exit</c>, records the patient as done (FR-SIM-3). Idle
/// servers are picked <see cref="RandomIdleSelection">at random</see> (D-017).
/// The legacy single-stage <see cref="Run()"/> is exactly a one-stage topology,
/// so Milestone-1 metrics stay numerically identical (output text excluded —
/// D-054).
/// </para>
/// </remarks>
public sealed class Engine
{
    private readonly Dictionary<int, Event> _activeEnds = new();
    private readonly List<Patient> _admitted = new();
    private readonly List<ServiceInterval> _intervals = new();
    private readonly Dictionary<int, int> _openSegments = new();

    private void CloseSegment(int id, double clock)
    {
        int index = _openSegments[id];
        _intervals[index] = _intervals[index] with { End = clock };
        _openSegments.Remove(id);
    }

    private readonly List<PatientRecord> _blocked = new();
    private readonly Dictionary<int, double> _exits = new();
    private int[] _observedArrivals = Array.Empty<int>();
    private double[] _completedService = Array.Empty<double>();
    private double[] _completedSojourn = Array.Empty<double>();

    private readonly EngineConfig? _config;
    private readonly TraceRandomSource _random;

    // Two arrival paths (D-211). With no configured arrival distribution the
    // engine keeps the legacy ExponentialSampler, which draws -ln(U)/λ exactly as
    // the Milestone-1 loop did, so the D-054 regression cannot move. With a
    // configured distribution it uses the same IDistributionSampler the service
    // stages use. The sampler is per-run because it is built after the seed is set.
    private ExponentialSampler? _legacyInterarrivalSampler;
    private IDistributionSampler? _arrivalSampler;

    // One service-time sampler per stage, rebuilt at the start of every run from
    // each StageSpec's EffectiveServiceDistribution, so stages need not share a
    // service family. A single shared sampler would force every stage to M/M/c.
    // Arrivals are configured on the topology: null
    // there keeps the Poisson process the M/M/c model defines (D-211).
    private IDistributionSampler[]? _serviceSamplers;
    private readonly IServerSelectionPolicy _serverSelection;
    private readonly ILogger _log;
    private ITraceSink? _traceSink;
    private bool _recordDraws;

    // Per-run CP exposure buffers: the FEL enqueue/dequeue log and every RNG
    // draw record, retained only for a CP patient-limit run and released at
    // the end of the run like the other run-scoped buffers.
    private List<FelTraceEntry>? _felLog;
    private List<TraceEvent>? _rngDrawLog;

    // Per-run chart samples (FR-UI-4 P2): waiting-time histograms and the
    // queue-length-over-time lines. Recorded only while a run is active, then
    // handed into StageMetrics and released so a later run starts clean.
    private List<WaitSample>[]? _stageWaitSamples;
    private List<WaitSample>[]? _stageUnfinishedWaitSamples;
    private List<QueueSample>[]? _stageQueueSeries;
    private List<BusySample>[]? _stageBusySeries;

    // Per-session serving and queue-area accumulators (FR-STAT-9, D-201). The
    // whole-run sums of these are the figures StageMetrics already reported, so
    // adding them cannot move the overview numbers: each interval of queue time and
    // each completion is attributed to exactly one session.
    private int[][]? _patientsServedBySession;
    private double[][]? _areaUnderQueueBySession;

    // Close-of-session bookkeeping (D-191): patients present per stage when
    // arrivals stopped, and each stage's last service end, which together give
    // the backlog and the drain time. All per-run, released like the buffers above.
    private double[]? _stageLastServiceEnd;
    private int[]? _backlogAtClose;
    private int[][]? _backlogPerSessionAtClose;
    private bool[]? _sessionBacklogCaptured;
    private bool _backlogCaptured;

    // Per-run generated-value samples (Phase 8A): the inter-arrival and service
    // times the RNG actually produced, retained so a later goodness-of-fit pass
    // can test the simulation output itself. Always recorded; released at the
    // end of the run like the chart buffers.
    private List<double>? _generatedInterArrivals;
    private List<List<double>>? _generatedServiceSamples;

    /// <summary>
    /// Creates an engine for a network run (no single-stage <see cref="EngineConfig"/>).
    /// </summary>
    /// <param name="random">The random source (must support seeding for reproducibility).</param>
    /// <param name="log">Serilog logger for the event trace.</param>
    /// <param name="serverSelection">Idle-server selection policy; defaults to
    /// <see cref="RandomIdleSelection"/> (D-017).</param>
    public Engine(IRandomSource random, ILogger log, IServerSelectionPolicy? serverSelection = null)
    {
        if (random is null)
            throw new ArgumentNullException(nameof(random));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _serverSelection = serverSelection ?? new RandomIdleSelection();

        // Every run draws through the transparent TraceRandomSource wrapper
        // (D-057): it forwards every draw unchanged and merely counts them, so
        // the engine can report what the RNG supplied without altering the
        // draw sequence that the Milestone-1 regression is pinned to.
        _random = new TraceRandomSource(random);
    }

    /// <summary>
    /// Creates an engine configured for the legacy single-stage M/M/c run.
    /// </summary>
    /// <param name="config">The run configuration (λ, μ, c, horizon, seed).</param>
    /// <param name="random">The random source (must support seeding for reproducibility).</param>
    /// <param name="log">Serilog logger for the event trace.</param>
    public Engine(EngineConfig config, IRandomSource random, ILogger log)
        : this(random, log)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Runs the classic single-stage M/M/c configuration to completion and
    /// returns the aggregate metrics.
    /// </summary>
    /// <remarks>
    /// Delegates to <see cref="Run(NetworkTopology, int, double)"/> with a
    /// one-stage topology built from the configuration. The event sequence and
    /// arithmetic are identical to the original Milestone-1 loop, so the known
    /// regression (seed 42: served = 29892, wait = 0.724) is a metric-level
    /// guard on this path (output text excluded — D-054).
    /// </remarks>
    /// <returns>The collected statistics of the run.</returns>
    public SimulationResult Run()
    {
        if (_config is null)
            throw new InvalidOperationException("No single-stage configuration was supplied; run a NetworkTopology instead.");

        // Keep Milestone-1 validation semantics (including the horizon bound)
        // before delegation.
        _config.Validate(); // throws UnstableSystemException when ρ ≥ 1 (FR-VAL-1)

        var topology = NetworkTopology.CreateSingleStage(
            _config.ArrivalRate, _config.ServiceRate, _config.ServerCount, _config.StageName);

        return Run(topology, _config.Seed, _config.HorizonMinutes, _config.TraceSink);
    }

    /// <summary>
    /// Runs a serial network topology to completion and returns the aggregate
    /// plus per-stage metrics.
    /// </summary>
    /// <param name="topology">The ordered stage configuration to simulate.</param>
    /// <param name="seed">Random seed for reproducibility (FR-VAL-3, default 42).</param>
    /// <param name="horizonMinutes">Length of the arrival-generation window in minutes (arrivals stop beyond it).</param>
    /// <param name="traceSink">Optional sink that receives the human-readable
    /// event trace (<see cref="ITraceSink"/>); null disables tracing.</param>
    /// <param name="maxCompletedPatients">Optional early stop: the run ends once
    /// this many patients have fully exited the system (used by the <c>trace</c>
    /// CLI to cap a trace at a fixed number of completions).</param>
    /// <returns>The collected statistics of the run.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="topology"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">If the horizon is not strictly positive or
    /// <paramref name="maxCompletedPatients"/> is less than 1.</exception>
    /// <exception cref="UnstableSystemException">If any stage has ρ ≥ 1 (FR-VAL-1).</exception>
    public SimulationResult Run(NetworkTopology topology, int seed = SeededRandomSource.DefaultSeed, double horizonMinutes = 10000,
        ITraceSink? traceSink = null, int? maxCompletedPatients = null)
    {
        if (topology is null)
            throw new ArgumentNullException(nameof(topology));
        if (horizonMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(horizonMinutes), horizonMinutes, "Horizon must be strictly positive.");
        if (maxCompletedPatients is < 1)
            throw new ArgumentOutOfRangeException(nameof(maxCompletedPatients), maxCompletedPatients, "The completion cap must be at least 1.");

        return RunCore(topology, seed, horizonMinutes, null, generatorDays: 0, traceSink, maxCompletedPatients);
    }

    /// <summary>
    /// Runs a serial network topology over a clinic calendar and returns the
    /// aggregate plus per-stage metrics.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The calendar anchors t = 0 at the day-0 arrival window (CONTEXT §5.1).
    /// Arrivals are generated as one continuous Poisson stream and admitted only
    /// on open weekdays inside the arrival window; arrivals landing elsewhere
    /// are gated out but the stream continues (the clinic's demand exists, the
    /// calendar is the admission gate). Services in progress keep running to
    /// completion, so a run drains past the last window (FR-SIM-6).
    /// </para>
    /// <para>
    /// <paramref name="generatorDays"/> counts operating sessions, not calendar
    /// days: closed weekdays between them are stepped over and not counted
    /// (FR-SIM-12, D-199). A 4-session run from Saturday spans five 1440-minute
    /// blocks — Sat, closed Sun, Mon, Tue, Wed — and its per-session series carry
    /// four entries with no row for the Sunday. The resolved list is on
    /// <see cref="SimulationResult.Sessions"/>.
    /// </para>
    /// <para>
    /// Operating time (D-018) is summed per operating session: first admitted
    /// arrival to last service end within that session, so overnight gaps never
    /// dilute utilisation.
    /// </para>
    /// </remarks>
    /// <param name="topology">The ordered stage configuration to simulate.</param>
    /// <param name="calendar">The clinic schedule (weekdays + arrival window).</param>
    /// <param name="generatorDays">Number of operating sessions over which arrivals are generated; closed weekdays between them are skipped and not counted (FR-SIM-12).</param>
    /// <param name="seed">Random seed for reproducibility (FR-VAL-3, default 42).</param>
    /// <param name="traceSink">Optional sink that receives the human-readable
    /// event trace (<see cref="ITraceSink"/>); null disables tracing.</param>
    /// <returns>The collected statistics of the run, including <see cref="SimulationResult.AdmittedPerSession"/>.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="topology"/> or <paramref name="calendar"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="generatorDays"/> &lt; 1.</exception>
    /// <exception cref="UnstableSystemException">If any stage has ρ ≥ 1 (FR-VAL-1).</exception>
    public SimulationResult Run(NetworkTopology topology, ClinicCalendar calendar, int generatorDays,
        int seed = SeededRandomSource.DefaultSeed, ITraceSink? traceSink = null)
    {
        if (topology is null)
            throw new ArgumentNullException(nameof(topology));
        if (calendar is null)
            throw new ArgumentNullException(nameof(calendar));
        if (generatorDays < 1)
            throw new ArgumentOutOfRangeException(nameof(generatorDays), generatorDays, "At least one operating session must be generated.");

        // The trace sink is forwarded (default null keeps calendar runs
        // trace-free exactly as before), matching the horizon overload.
        return RunCore(topology, seed, horizonMinutes: 0, calendar, generatorDays, traceSink, maxCompletedPatients: null);
    }

    /// <summary>
    /// Runs a CP-based patient-limit simulation: the Poisson cumulative
    /// probability table fixes a finite patient count, seeded stochastic
    /// inter-arrival and service times are generated for those patients, and
    /// the run ends when every patient exits and the FEL is empty.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unlike the horizon and calendar overloads this path has no fixed arrival
    /// window and does not apply the steady-state stability refusal
    /// (<c>ρ ≥ 1</c>): the batch is finite, so patients are always eventually
    /// served by the serial network and the simulation drains to the last
    /// departure.
    /// </para>
    /// <para>
    /// For <c>λ = 2.89</c> the CP table cutoff is <c>x = 18</c> (CP(17) rounds
    /// to 0.999999998, CP(18) to 1.000000000), so 18 patients are generated
    /// with zero-based identifiers P0–P17. Total duration equals the last
    /// departure time.
    /// </para>
    /// </remarks>
    /// <param name="topology">The ordered stage configuration to simulate.</param>
    /// <param name="seed">Random seed for reproducibility (FR-VAL-3, default 42).</param>
    /// <param name="traceSink">Optional sink receiving the event trace.</param>
    /// <returns>The collected statistics, CP table, RNG draws, FEL history and patient timings.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="topology"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">If the Poisson CP table cannot be built for the topology arrival rate.</exception>
    public SimulationResult RunCpPatientLimit(NetworkTopology topology, int seed = SeededRandomSource.DefaultSeed,
        ITraceSink? traceSink = null)
    {
        if (topology is null)
            throw new ArgumentNullException(nameof(topology));

        var cpTable = PoissonCumulativeTable.Build(topology.ArrivalRate);
        return RunCore(topology, seed, horizonMinutes: 0, calendar: null, generatorDays: 0, traceSink,
            maxCompletedPatients: null, cpTable);
    }

    private SimulationResult RunCore(
        NetworkTopology topology,
        int seed,
        double horizonMinutes,
        ClinicCalendar? calendar,
        int generatorDays,
        ITraceSink? traceSink,
        int? maxCompletedPatients,
        PoissonCumulativeTable? cpTable = null)
    {
        // Stability check first: refuses with every unstable stage listed
        // (FR-VAL-1). The RNG is seeded only after the check, so a refusal
        // never consumes draws. CP patient-limit runs are finite batches, so
        // they validate configuration only and bypass the ρ ≥ 1 refusal.
        if (cpTable is null)
            topology.Validate();
        else
            topology.ValidateConfiguration();


        // Per-run trace target; null means no tracing for this run. Seeding the
        // wrapper resets its draw counter, so draw numbers always start at #1.
        _traceSink = traceSink is { RecordsEvents: true } ? traceSink : null;
        _recordDraws = _traceSink?.RecordsDraws == true;
        _felLog = cpTable is not null ? new List<FelTraceEntry>() : null;
        _rngDrawLog = cpTable is not null ? new List<TraceEvent>() : null;
        _random.SetSeed(seed);
        if (_recordDraws || _rngDrawLog is not null)
            EmitTrace(TraceEventType.Rng, 0, patientId: null, stageName: null, serverId: null, queueLength: null, details: $"seed={seed}");
        if (cpTable is not null)
        {
            _log.Information("Simulation start: stages={Stages} λ0={ArrivalRate} seed={Seed} method=CP-Based Patient Limit with Stochastic Timings cutoffX={CutoffX} patientLimit={PatientLimit} generatedPatients={GeneratedPatients} ρs=[{Rhos}]",
                string.Join(" → ", topology.StageSpecs.Select(s => $"{s.Name}(c={s.ServerCount}, μ={s.ServiceRate:F3})")),
                topology.ArrivalRate, seed, cpTable.CutoffX, cpTable.PatientLimit, cpTable.GeneratedPatientCount,
                string.Join(",", Enumerable.Range(0, topology.StageSpecs.Count).Select(i => topology.RhoFor(i).ToString("0.##"))));
        }
        else if (calendar is null)
        {
            _log.Information("Simulation start: stages={Stages} λ0={ArrivalRate} seed={Seed} horizon={Horizon} ρs=[{Rhos}]",
                string.Join(" → ", topology.StageSpecs.Select(s => $"{s.Name}(c={s.ServerCount}, μ={s.ServiceRate:F3})")),
                topology.ArrivalRate, seed, horizonMinutes,
                string.Join(",", Enumerable.Range(0, topology.StageSpecs.Count).Select(i => topology.RhoFor(i).ToString("0.##"))));
        }
        else
        {
            _log.Information("Simulation start: stages={Stages} λ0={ArrivalRate} seed={Seed} sessions={Sessions} window={Window} start-day={StartDay} ρs=[{Rhos}]",
                string.Join(" → ", topology.StageSpecs.Select(s => $"{s.Name}(c={s.ServerCount}, μ={s.ServiceRate:F3})")),
                topology.ArrivalRate, seed, generatorDays,
                $"{calendar.FormatClock(0)}–{calendar.FormatClock(calendar.OpenDurationMinutes)}",
                calendar.StartDayOfWeek,
                string.Join(",", Enumerable.Range(0, topology.StageSpecs.Count).Select(i => topology.RhoFor(i).ToString("0.##"))));
        }

        // Fresh per-run runtime state: queues and servers never leak between runs.
        var gate = calendar is null ? null : new CalendarGate(calendar, generatorDays, topology.StageSpecs.Count);

        // Number of operating sessions the per-session series carry: the calendar's
        // own count, or one implicit session for a horizon run (FR-STAT-9).
        int sessionCount = gate?.SessionCount ?? 1;

        var stages = Enumerable.Range(0, topology.StageSpecs.Count)
            .Select(i => topology.CreateStage(i))
            .ToArray();

        // Per-stage service samplers (Phase 8I). Each stage dispatches on its own
        // family, so M/D/c and M/M/c and M/E2/c can sit in the same network.
        //
        // Building the samplers consumes no draws — the factory only validates the
        // spec — so this does not perturb the RNG stream. For a stage with no
        // explicit distribution the spec resolves to Exponential with mean 1/μ, and
        // ExponentialDistributionSampler draws exactly one uniform and applies the
        // same -ln(U)/λ inverse CDF as the legacy ExponentialSampler did. The
        // exponential draw sequence is therefore unchanged, which is what keeps the
        // D-054 regression (seed 42: served = 29892, wait = 0.724) passing.
        _serviceSamplers = topology.StageSpecs
            .Select(spec => DistributionSamplerFactory.Create(spec.EffectiveServiceDistribution, _random))
            .ToArray();

        // Arrival process (D-211). Null keeps the classic Poisson process through the
        // legacy sampler, so the draw sequence — and the D-054 regression — is
        // bit-identical to every earlier release. A configured spec goes through the
        // same factory as service times, so M/D/1, M/E2/1, G/LN/c and the rest are
        // one code path rather than a family switch in the event loop.
        // D-211/D-212 CP extension: a CP patient-limit run always uses the
        // classic exponential Poisson inter-arrival sampler (the CP table is
        // derived from Poisson(λ)), while service stages keep their own families.
        _legacyInterarrivalSampler = cpTable is not null || topology.ArrivalDistribution is null
            ? new ExponentialSampler(_random)
            : null;
        _arrivalSampler = cpTable is null && topology.ArrivalDistribution is not null
            ? DistributionSamplerFactory.Create(topology.EffectiveArrivalDistribution, _random)
            : null;

        _activeEnds.Clear();
        _admitted.Clear();
        _intervals.Clear();
        _openSegments.Clear();
        _blocked.Clear();
        _exits.Clear();
        _observedArrivals = new int[stages.Length];
        _completedService = new double[stages.Length];
        _completedSojourn = new double[stages.Length];
        var fel = new FEL();

        var inService = new Dictionary<int, Patient>();          // patientId -> patient being served
        var patientServer = new Dictionary<int, Server>();       // patientId -> server serving them

        double clock = 0;
        var areaUnderQueue = new double[stages.Length];          // time-integrated queue length per stage (§4 statistics)
        var lastMetricTime = new double[stages.Length];
        var stageWaitMinutes = new double[stages.Length];        // total wait accumulated at each stage
        double totalSystemMinutes = 0;                           // whole-journey times of completed patients
        int completed = 0;
        int nextPatientId = cpTable is not null ? 0 : 1;

        // Chart-sample buffers, released into StageMetrics at the end.
        _stageWaitSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<WaitSample>()).ToArray();
        // Censored waits of patients still queued when the run stops (D-224).
        // Kept separate so a made-up censored value never reaches the average
        // wait; only the histogram consumes this buffer.
        _stageUnfinishedWaitSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<WaitSample>()).ToArray();
        _stageQueueSeries = Enumerable.Range(0, stages.Length).Select(_ => new List<QueueSample>()).ToArray();
        _stageBusySeries = Enumerable.Range(0, stages.Length).Select(_ => new List<BusySample>()).ToArray();

        // Per-session serving and queue-area buffers (FR-STAT-9). A horizon run has a
        // single implicit session, so the per-session series then carry the whole-run
        // figures — the same shape the close-of-session series take in that case.
        _patientsServedBySession = Enumerable.Range(0, sessionCount)
            .Select(_ => new int[stages.Length]).ToArray();
        _areaUnderQueueBySession = Enumerable.Range(0, sessionCount)
            .Select(_ => new double[stages.Length]).ToArray();

        // Close-of-session buffers (D-191). The per-day arrays exist only for a
        // calendar run; a horizon run has a single close.
        _stageLastServiceEnd = new double[stages.Length];
        _backlogAtClose = new int[stages.Length];
        _backlogPerSessionAtClose = gate is null
            ? null
            : Enumerable.Range(0, gate.SessionCount).Select(_ => new int[stages.Length]).ToArray();
        _sessionBacklogCaptured = gate is null ? null : new bool[gate.SessionCount];
        _backlogCaptured = false;

        // Generated-value buffers (Phase 8A): one inter-arrival list and one
        // service-time list per stage. Always retained, released after the run.
        _generatedInterArrivals = new List<double>();
        _generatedServiceSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<double>()).ToList();

        // First patient at t = 0 (CONTEXT §4.3): P0 for CP runs, patient 1
        // for the legacy horizon/calendar runs.
        EnqueueFel(fel, new Event(0, EventType.Arrival, nextPatientId));

        // Arrivals stop at this instant, and the run then drains whatever is still
        // in the system (FR-SIM-6). It is the "close" the backlog is measured at:
        // the admitted load that arrived inside the session and had not yet been
        // served when the session ended (D-191). A CP run has no close of
        // arrivals (it stops by patient count and drains), so no backlog is
        // captured for it.
        double closeTime = gate is not null ? gate.StopTime
            : cpTable is not null ? double.PositiveInfinity
            : horizonMinutes;

        while (fel.Count > 0)
        {
            Event evt = fel.Dequeue();
            _felLog?.Add(new FelTraceEntry(evt.Time, "dequeue", evt.Type, evt.PatientId, fel.Count));
            // An interrupted completion is stale, even if the patient is now
            // receiving service again. Ignore it before advancing simulated time.
            if (evt.Type != EventType.Arrival &&
                (!_activeEnds.TryGetValue(evt.PatientId, out var active) || !ReferenceEquals(active, evt)))
                continue;
            clock = evt.Time;

            // The session the interval that just elapsed belongs to, captured BEFORE
            // the cursor moves: the interval that spans a session boundary — a drain
            // running into the next block — stays on the session that produced the
            // work, the same rule the drain figures follow. Capturing it after
            // AdvanceTo would hand the previous session's overnight queueing to the
            // session that has not opened yet (FR-STAT-9).
            int intervalSession = gate?.CurrentSessionIndex ?? 0;

            // Calendar bookkeeping must be current before any admission or
            // service-accounting decision in this event.
            gate?.AdvanceTo(clock);

            // Capture the backlog at the close of arrivals (D-191). Events are
            // processed in time order and the run always has one at or after the
            // close whenever anyone was still in the system, so this lands exactly
            // on the close and never twice. A run that ends before the close never
            // had a backlog to clear, so it stays at zero.
            if (gate is not null)
            {
                // Calendar run: captured at the close of EACH operating session, so
                // a multi-day run can report a per-session average rather than one
                // number for the whole horizon. The gate attributes trailing drain
                // to the session that produced it, so work spilling past midnight —
                // or across a closed day — stays on the session it belongs to.
                int session = gate.CurrentSessionIndex;
                if (!_sessionBacklogCaptured![session] && clock >= gate.CloseTimeForSession(session))
                {
                    for (int i = 0; i < stages.Length; i++)
                        _backlogPerSessionAtClose![session][i] = stages[i].Queue.Count + stages[i].Servers.Count(s => s.IsBusy);
                    _sessionBacklogCaptured![session] = true;
                }
            }
            else if (!_backlogCaptured && clock >= closeTime)
            {
                // Horizon run: there is one close, at the end of the arrival window.
                for (int i = 0; i < stages.Length; i++)
                    _backlogAtClose![i] = stages[i].Queue.Count + stages[i].Servers.Count(s => s.IsBusy);
                _backlogCaptured = true;
            }

            // Time-weighted queue length: each stage's queue sampled throughout
            // the interval [lastMetricTime, clock] held its previous length.
            for (int i = 0; i < stages.Length; i++)
            {
                double elapsed = clock - lastMetricTime[i];
                areaUnderQueue[i] += stages[i].Queue.Count * elapsed;
                _areaUnderQueueBySession![intervalSession][i] += stages[i].Queue.Count * elapsed;
                lastMetricTime[i] = clock;
            }

            if (_log.IsEnabled(Serilog.Events.LogEventLevel.Debug))
            {
                _log.Debug("t={Clock:0.###} {Type} patient={PatientId} queueLen={QueueLen} stageQueues=[{StageQueueLens}] servers=[{ServerStates}]",
                    clock, evt.Type, evt.PatientId, stages[0].Queue.Count,
                    string.Join(",", stages.Select(s => s.Queue.Count)), ServerStateString(stages));
            }

            bool admittedArrival = false;
            switch (evt.Type)
            {
                case EventType.Arrival:
                    admittedArrival = HandleArrival(evt, clock, topology, stages, topology.ArrivalRate, fel,
                        inService, patientServer, ref nextPatientId, stageWaitMinutes,
                        gate, horizonMinutes, cpTable);
                    break;

                case EventType.ReceptionEnd:
                case EventType.ScreeningEnd:
                case EventType.DoctorEnd:
                    HandleServiceEnd(evt, clock, stages, topology, fel, inService, patientServer,
                        stageWaitMinutes, ref totalSystemMinutes, ref completed, gate);
                    break;

                default:
                    // The five event types above are the only ones the engine can
                    // schedule; anything else indicates an internal bug.
                    throw new InvalidOperationException($"Event type {evt.Type} is not supported by the engine.");
            }

            // One (time, length) and one busy-server point per state-changing
            // event per stage. Gated arrivals (outside the operating window)
            // change nothing: they are counted as not admitted, but sampling them
            // would scatter flat zero points across closed nights and days and
            // stretch the charts' operating axis with dead time.
            if (evt.Type != EventType.Arrival || admittedArrival)
            {
                for (int i = 0; i < stages.Length; i++)
                {
                    _stageQueueSeries![i].Add(new QueueSample(clock, stages[i].Queue.Count));
                    _stageBusySeries![i].Add(new BusySample(
                        clock, stages[i].Servers.Count(server => server.IsBusy)));
                }
            }

            // Optional early stop (trace runs): once the requested number of
            // patients have fully left the system, stop exactly at the next
            // event boundary so the partial metric state stays consistent.
            if (maxCompletedPatients is { } cap && completed >= cap)
                break;
        }

        // Patients still QUEUED when the loop stopped have a censored wait:
        // they have been waiting since arrival but have not started service.
        // Patients in service are excluded — their wait ended at service start
        // and they already have a completed sample (D-224). Every GUI run drains
        // fully, so this loop normally adds nothing; it is a correctness guard
        // for maxCompletedPatients (CLI `trace --patients N`) and future stops.
        for (int i = 0; i < stages.Length; i++)
        {
            foreach (var patient in stages[i].Queue.Snapshot())
            {
                _stageUnfinishedWaitSamples![i].Add(
                    new WaitSample(clock, clock - (patient.InterruptedAt ?? patient.ArrivalTime)));
            }
        }

        // Operating time = time from first arrival (t=0) to last service end
        // (D-018). In a horizon run the FEL drains at the last service end, so
        // `clock` is exactly that (FR-SIM-6). In a calendar run the denominator
        // is summed per operating session so overnight gaps and closed days do not
        // dilute utilisation.
        double operatingTime = gate is not null ? gate.OperatingTimeMinutes : clock;

        var stageMetrics = stages.Select((stage, i) =>
        {
            var perServerUtil = stage.Servers
                .Select(s => s.Utilisation(operatingTime)) // asserts 0 ≤ util ≤ 1 (FR-VAL-2)
                .ToArray();
            int servedHere = stage.Servers.Sum(s => s.PatientsServed);

            // Drain is measured from the close of arrivals to the stage's last
            // service end. A stage that finished serving before the close — or that
            // never saw a patient — has nothing to drain, hence the clamp (D-191).
            double drain = Math.Max(0.0, _stageLastServiceEnd![i] - closeTime);

            // Per-session figures for the per-session totals table (FR-STAT-9). The
            // wait samples are bucketed by the session their timestamp falls in, so a
            // session that admitted nobody cannot inherit its neighbour's waits.
            var waitSamples = _stageWaitSamples![i];
            var servedBySession = new int[sessionCount];
            var meanWaitBySession = new double?[sessionCount];
            var meanQueueLengthBySession = new double?[sessionCount];

            if (gate is not null)
            {
                for (int s = 0; s < sessionCount; s++)
                {
                    servedBySession[s] = _patientsServedBySession![s][i];

                    var waits = waitSamples.Where(w => gate.SessionIndexAt(w.Time) == s).ToArray();
                    meanWaitBySession[s] = waits.Length > 0 ? waits.Average(w => w.Minutes) : null;

                    // Absent means "no value", not "zero": a session with no admitted
                    // arrival has no operating time to divide by, and a session where
                    // the stage neither served nor held anyone was genuinely idle.
                    // A session where patients waited but none completed yet DOES
                    // report a queue mean, because the queue was not empty.
                    double sessionOperatingTime = gate.OperatingTimeMinutesForSession(s);
                    double sessionArea = _areaUnderQueueBySession![s][i];
                    bool idle = servedBySession[s] == 0 && sessionArea == 0;
                    meanQueueLengthBySession[s] = !idle && sessionOperatingTime > 0
                        ? sessionArea / sessionOperatingTime
                        : null;
                }
            }
            else
            {
                // Horizon run: one implicit session carrying the whole-run figures,
                // so the per-session table is still a projection of collected data.
                servedBySession[0] = servedHere;
                meanWaitBySession[0] = servedHere > 0 ? stageWaitMinutes[i] / servedHere : null;
                meanQueueLengthBySession[0] = operatingTime > 0 ? areaUnderQueue[i] / operatingTime : null;
            }

            return new StageMetrics
            {
                StageName = stage.Name,
                ArrivalRate = stage.EffectiveArrivalRate,
                ObservedArrivals = _observedArrivals[i],
                ObservedArrivalRate = operatingTime > 0 ? _observedArrivals[i] / operatingTime : 0,
                AverageServiceMinutes = servedHere > 0 ? _completedService[i] / servedHere : 0,
                AverageStageTimeMinutes = servedHere > 0 ? _completedSojourn[i] / servedHere : 0,
                ServerCount = stage.ServerCount,
                ServiceRate = stage.ServiceRate,
                Rho = stage.Rho,
                PatientsServed = servedHere,
                AverageWaitMinutes = servedHere > 0 ? stageWaitMinutes[i] / servedHere : 0,
                AverageQueueLength = operatingTime > 0 ? areaUnderQueue[i] / operatingTime : 0,
                StageUtilisation = perServerUtil.Length > 0 ? perServerUtil.Average() : 0,
                PerServerUtilisation = perServerUtil,
                ThroughputPerMinute = operatingTime > 0 ? servedHere / operatingTime : 0,
                WaitingTimeSamples = _stageWaitSamples![i],
                UnfinishedWaitSamples = _stageUnfinishedWaitSamples![i],
                QueueLengthSeries = _stageQueueSeries![i],
                BusyServersSeries = _stageBusySeries![i],
                // The scalars keep their original meaning: the state at the FINAL
                // close of the run (D-193). The series carries one entry per
                // operating session, so a multi-day average can be computed from
                // real per-stage numbers instead of one day's figure reused.
                BacklogAtClose = gate is not null
                    ? _backlogPerSessionAtClose![gate.SessionCount - 1][i]
                    : _backlogAtClose![i],
                DrainMinutes = drain,
                BacklogAtCloseBySession = gate is null
                    ? new[] { _backlogAtClose![i] }
                    : Enumerable.Range(0, gate.SessionCount)
                        .Select(s => _backlogPerSessionAtClose![s][i]).ToArray(),
                DrainMinutesBySession = gate is null
                    ? new[] { drain }
                    : Enumerable.Range(0, gate.SessionCount)
                        .Select(s => gate.DrainMinutesForSession(s, i)).ToArray(),
                PatientsServedBySession = servedBySession,
                MeanWaitMinutesBySession = meanWaitBySession,
                MeanQueueLengthBySession = meanQueueLengthBySession,
            };
        }).ToArray();

        // Per-session close-of-session figures for a multi-day average (D-191). The
        // backlog is the whole system's count at that session's close; the drain is
        // that session's close to its last service end, reusing the same service-end
        // bookkeeping the operating-time denominator is built from. One entry per
        // operating session — a closed day has no session and so contributes no row
        // (FR-SIM-12).
        int[] backlogPerSession = gate is null
            ? Array.Empty<int>()
            : Enumerable.Range(0, gate.SessionCount)
                .Select(s => _backlogPerSessionAtClose![s].Sum())
                .ToArray();
        double[] drainPerSession = gate is null
            ? Array.Empty<double>()
            : Enumerable.Range(0, gate.SessionCount)
                .Select(s => gate.DrainMinutesForSession(s))
                .ToArray();

        // Release the per-run buffers; a later run allocates fresh ones.
        var generatedInterArrivals = _generatedInterArrivals!;
        var generatedServiceSamplesByStage = _generatedServiceSamples!
            .Select(samples => (IReadOnlyList<double>)samples)
            .ToList();
        var cpRngDraws = _rngDrawLog?.ToArray() ?? Array.Empty<TraceEvent>();
        var felHistory = _felLog?.ToArray() ?? Array.Empty<FelTraceEntry>();
        _stageWaitSamples = null;
        _stageUnfinishedWaitSamples = null;
        _stageQueueSeries = null;
        _stageBusySeries = null;
        _patientsServedBySession = null;
        _areaUnderQueueBySession = null;
        _stageLastServiceEnd = null;
        _backlogAtClose = null;
        _backlogPerSessionAtClose = null;
        _sessionBacklogCaptured = null;
        _generatedInterArrivals = null;
        _generatedServiceSamples = null;
        _felLog = null;
        _rngDrawLog = null;
        _serviceSamplers = null;
        _legacyInterarrivalSampler = null;
        _arrivalSampler = null;

        double[] perServerUtilisation = stageMetrics
            .SelectMany(m => m.PerServerUtilisation)
            .ToArray();

        foreach (var patient in _admitted)
        {
            if (_openSegments.ContainsKey(patient.Id))
                CloseSegment(patient.Id, clock);
            else if (!_exits.ContainsKey(patient.Id))
                _intervals.Add(new(patient.Id, patient.StageIndex, null,
                    patient.InterruptedAt ?? patient.ArrivalTime, clock, clock));
        }

        return new SimulationResult
        {
            Intervals = _intervals.ToArray(),
            TotalPatientsServed = completed,
            Topology = topology,
            Seed = seed,
            PriorityWeights = topology.PriorityWeights.ToArray(),
            Patients = _admitted.Select(patient => new PatientRecord(patient.Id, patient.Priority,
                patient.SystemArrivalTime, _exits.TryGetValue(patient.Id, out double exit) ? exit : null,
                false, patient.TotalWait, patient.Interruptions)).Concat(_blocked).OrderBy(patient => patient.PatientId).ToArray(),
            AverageWaitMinutes = completed > 0
                ? (topology.PriorityWeights.Count > 0
                    ? _admitted.Where(patient => _exits.ContainsKey(patient.Id)).Sum(patient => patient.TotalWait)
                    : stageWaitMinutes.Sum()) / completed
                : 0,
            AverageSystemTimeMinutes = completed > 0 ? totalSystemMinutes / completed : 0,
            AverageQueueLength = stageMetrics.Length > 0 ? stageMetrics.Average(m => m.AverageQueueLength) : 0,
            StageUtilisation = stageMetrics.Length > 0 ? stageMetrics.Average(m => m.StageUtilisation) : 0,
            PerServerUtilisation = perServerUtilisation,
            ThroughputPerMinute = operatingTime > 0 ? completed / operatingTime : 0,
            OperatingTimeMinutes = operatingTime,
            RequestedHorizonMinutes = gate is null && cpTable is null ? horizonMinutes : null,
            StageMetrics = stageMetrics,
            AdmittedPerSession = gate?.AdmittedPerSession ?? Array.Empty<int>(),
            NotAdmittedArrivals = gate?.NotAdmittedArrivals ?? 0,
            BacklogPerSession = backlogPerSession,
            DrainPerSession = drainPerSession,
            Sessions = gate?.Sessions ?? Array.Empty<ClinicSession>(),
            SessionLengthMinutes = calendar?.OpenDurationMinutes ?? 0,
            SessionStartDay = gate is not null && gate.SessionCount > 0
                ? gate.Sessions[0].DayOfWeek
                : null,
            GeneratorDays = gate?.SessionCount ?? 0,
            GeneratedInterArrivalSamples = generatedInterArrivals,
            GeneratedServiceSamplesByStage = generatedServiceSamplesByStage,
            ArrivalMethod = cpTable is not null
                ? ArrivalGenerationMethod.CpPatientLimit
                : ArrivalGenerationMethod.Exponential,
            CpTable = cpTable,
            RngDraws = cpRngDraws,
            FelHistory = felHistory,
        };
    }

    private bool HandleArrival(
        Event evt,
        double clock,
        NetworkTopology topology,
        IReadOnlyList<Stage> stages,
        double arrivalRate,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        ref int nextPatientId,
        double[] stageWaitMinutes,
        CalendarGate? gate,
        double horizonMinutes,
        PoissonCumulativeTable? cpTable)
    {
        // A calendar run admits only arrivals that land inside an open-day
        // window; everything else is gated out but the Poisson stream still
        // advances (the demand exists, the calendar is the admission gate).
        bool inWindow = gate is null || gate.IsInWindow(clock);

        var stage = stages[0];

        int priority = DrawPriority(topology.PriorityWeights, clock);

        bool admitted = inWindow && (gate is null || gate.TryAdmit(clock));
        if (!admitted)
        {
            // FR-STAT-10: the generator produced this arrival and the calendar
            // gate refused it (outside the opening window on a closed day or
            // outside the session's arrival window).
            gate?.NoteNotAdmitted();
            _blocked.Add(new PatientRecord(evt.PatientId, priority, clock, null, true, 0, 0));
            _log.Debug("    -> arrival not admitted (outside the opening window): patient={PatientId}", evt.PatientId);
        }
        else
        {
            var patient = new Patient(evt.PatientId, clock, stageIndex: 0) { Priority = priority };
            _admitted.Add(patient);
            patient.StageArrivalOrder = ++_observedArrivals[0];

            // Arrival row: the arriving patient is present in the stage whether
            // they are queued or served at once, so q = queue + 1.
            EmitTrace(TraceEventType.Arrival, clock, patient.Id, stage.Name, serverId: null, stage.Queue.Count + 1, details: topology.PriorityWeights.Count > 0 ? $"priority {patient.Priority}" : null);

            if (TryPreempt(patient, stage, clock, fel, inService, patientServer, stageWaitMinutes, gate))
            {
                // The arrival starts on the interrupted server.
            }
            else if (stage.HasIdleServer)
            {
                int drawsBefore = _random.DrawCount;
                var server = _serverSelection.SelectIdleServer(stage.Servers, _random);
                if (_recordDraws || _rngDrawLog is not null)
                    EmitRngDrawIfDrawn(clock, drawsBefore, $"select idle server at {stage.Name} → server {server.Id}");
                StartService(patient, server, stage, clock, fel, inService, patientServer, stageWaitMinutes, gate);
            }
            else
            {
                stage.Queue.Enqueue(patient);
                _log.Debug("    -> queued patient={PatientId}, queueLen={QueueLen}", patient.Id, stage.Queue.Count);
            }
        }

        if (cpTable is not null)
        {
            // CP patient-limit batch: schedule only the finite set P0..P(N-1).
            // The final patient has no following arrival, so no extra draw is
            // consumed beyond the N-1 gaps, and there is no horizon cutoff.
            if (nextPatientId + 1 < cpTable.GeneratedPatientCount)
            {
                double cpInterArrival = _legacyInterarrivalSampler!.Sample(arrivalRate);
                double cpNextArrivalTime = clock + cpInterArrival;
                _log.Debug("    -> CP inter-arrival draw={Draw:0.####} min, next arrival t={Time:0.###}",
                    cpInterArrival, cpNextArrivalTime);
                EmitRngDraw(clock, FormattableString.Invariant(
                    $"inter-arrival {cpInterArrival:0.000} min (next arrival at t={cpNextArrivalTime:0.000})"));
                _generatedInterArrivals!.Add(cpInterArrival);
                nextPatientId++;
                EnqueueFel(fel, new Event(cpNextArrivalTime, EventType.Arrival, nextPatientId));
            }

            return admitted;
        }

        // Schedule the next arrival only inside the arrival window — horizon
        // mode stops at [0, horizon) (FR-SIM-5), calendar mode stops at the
        // end of the last generated day's window. The inter-arrival draw is
        // logged (FR-VAL-4).
        double interArrival = _legacyInterarrivalSampler is not null
            ? _legacyInterarrivalSampler.Sample(arrivalRate)
            : NextPositiveArrival(_arrivalSampler!);
        double nextArrivalTime = clock + interArrival;
        _log.Debug("    -> inter-arrival draw={Draw:0.####} min, next arrival t={Time:0.###}",
            interArrival, nextArrivalTime);
        if (_recordDraws) EmitRngDraw(clock, FormattableString.Invariant(
            $"inter-arrival {interArrival:0.000} min (next arrival at t={nextArrivalTime:0.000})"));

        double stopTime = gate is not null ? gate.StopTime : horizonMinutes;
        if (nextArrivalTime < stopTime)
        {
            // Retain the draw that actually produced the next arrival (Phase 8A);
            // a draw beyond the window is discarded exactly as before.
            _generatedInterArrivals!.Add(interArrival);
            nextPatientId++;
            EnqueueFel(fel, new Event(nextArrivalTime, EventType.Arrival, nextPatientId));
        }

        return admitted;
    }

    private void StartService(
        Patient patient,
        Server server,
        Stage stage,
        double clock,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes,
        CalendarGate? gate)
    {
        bool resuming = patient.RemainingService.HasValue;
        double entered = patient.InterruptedAt ?? patient.ArrivalTime;
        double wait = clock - entered;
        _openSegments.Add(patient.Id, _intervals.Count);
        _intervals.Add(new(patient.Id, patient.StageIndex, server.Id, entered, clock, clock));
        if (!resuming)
            patient.MarkServiceStarted(clock);
        patient.InterruptedAt = null;
        patient.StageWait += wait;
        patient.TotalWait += wait;
        server.StartService(clock);
        inService[patient.Id] = patient;
        patientServer[patient.Id] = server;

        stageWaitMinutes[patient.StageIndex] += wait; // wait = start - stage arrival

        // The wait is stamped with the clock so it can be attributed to an operating
        // session later (FR-STAT-9, D-201). The value is unchanged, so the histogram
        // bins are identical to the ones the bare-double list produced.
        if (stage.Discipline != QueueDiscipline.Preemptive)
            _stageWaitSamples![patient.StageIndex].Add(new WaitSample(clock, wait)); // P2 waiting-time histogram

        // Start row: q is the stage queue after any dequeue (the caller already
        // dequeued the patient that starts here), i.e. how many are left behind.
        EmitTrace(TraceEventType.StartService, clock, patient.Id, stage.Name, server.Id, stage.Queue.Count, details: resuming ? "resume remaining service" : null);

        // Phase 8I: the stage's own sampler, not a shared exponential. Index by the
        // patient's stage rather than the local `stage` so this stays correct for the
        // routing path too.
        double serviceTime = patient.RemainingService ?? _serviceSamplers![patient.StageIndex].NextSample();
        patient.RemainingService = null;
        if (!resuming)
            _generatedServiceSamples![patient.StageIndex].Add(serviceTime); // Phase 8A: retain the drawn service time per stage
        if ((_recordDraws || _rngDrawLog is not null) && !resuming) EmitRngDraw(clock, FormattableString.Invariant(
            $"service time {serviceTime:0.000} min at {stage.Name} s{server.Id} (end at t={clock + serviceTime:0.000})"));
        _log.Debug("    -> service start server={ServerId}, service-time draw={Draw:0.####} min, end t={Time:0.###}",
            server.Id, serviceTime, clock + serviceTime);

        var completion = new Event(clock + serviceTime, EndEventTypeForStage(patient.StageIndex), patient.Id);
        _activeEnds[patient.Id] = completion;
        EnqueueFel(fel, completion);
    }

    private void HandleServiceEnd(
        Event evt,
        double clock,
        Stage[] stages,
        NetworkTopology topology,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes,
        ref double totalSystemMinutes,
        ref int completed,
        CalendarGate? gate)
    {
        var patient = inService[evt.PatientId];
        var server = patientServer[evt.PatientId];
        var stage = stages[patient.StageIndex];

        // The per-stage drain is recorded here, not at the event switch above,
        // because this is the first point where the completing patient's stage is
        // known (D-193). Recording it in the switch would have meant guessing the
        // stage index from the event type and keeping that mapping in step with
        // HandleServiceEnd's own.
        gate?.NoteServiceEnd(clock, patient.StageIndex);

        // The same session attribution for the per-session served count (FR-STAT-9):
        // a completion that spills past its session's close stays on the session that
        // produced the work, which is what NoteServiceEnd just recorded the drain under.
        if (gate is not null)
            _patientsServedBySession![gate.CurrentSessionIndex][patient.StageIndex]++;

        _activeEnds.Remove(patient.Id);
        if (stage.Discipline == QueueDiscipline.Preemptive)
            _stageWaitSamples![patient.StageIndex].Add(new WaitSample(clock, patient.StageWait));
        double sojourn = clock - patient.ArrivalTime;
        _completedSojourn[patient.StageIndex] += sojourn;
        _completedService[patient.StageIndex] += Math.Max(0, sojourn - patient.StageWait);
        patient.MarkServiceCompleted(clock);
        CloseSegment(patient.Id, clock);
        server.EndService(clock);
        inService.Remove(evt.PatientId);
        patientServer.Remove(evt.PatientId);

        // Last service end per stage: the backlog present when arrivals stopped is
        // drained once every patient present at that moment has completed, so the
        // stage's drain time is measured from the close of arrivals to here (D-191).
        var lastEnd = _stageLastServiceEnd!;
        if (clock > lastEnd[patient.StageIndex])
            lastEnd[patient.StageIndex] = clock;

        // Default flow: the next stage, and the last stage exits.
        int nextIndex = patient.StageIndex + 1;
        bool exits = nextIndex >= stages.Length;

        // Probabilistic exit after the exit stage (FR-SIM-3): draw U against p_exit.
        if (!exits && patient.StageIndex == topology.ExitStageIndex)
        {
            double u = _random.NextDouble();
            bool leaves = u < topology.ExitProbability;
            if (_recordDraws || _rngDrawLog is not null) EmitRngDraw(clock, FormattableString.Invariant(
                $"routing draw U={u:0.####} vs p_exit={topology.ExitProbability:0.####} → {(leaves ? "exit" : "continue to " + stages[nextIndex].Name)}"));
            _log.Debug("    -> routing draw={Draw:0.####} p_exit={PExit:0.####}", u, topology.ExitProbability);
            exits = leaves;
        }

        // End row is emitted after the routing decision, so a patient who exits
        // at a stage is not first recorded as going to the next stage and then as
        // an exit. q is still the queue the freed server is about to draw from,
        // because routing only ever touches the destination's queue, never this one.
        EmitTrace(TraceEventType.EndService, clock, patient.Id, stage.Name, serverId: null,
            stage.Queue.Count, exits ? "→ exit" : $"→ {stages[nextIndex].Name}");

        if (exits)
        {
            totalSystemMinutes += clock - patient.SystemArrivalTime;
            completed++;
            _exits[patient.Id] = clock;
            // Exit row: the patient has left the system, so no stage queue applies.
            EmitTrace(TraceEventType.Exit, clock, patient.Id, stageName: null, serverId: null, queueLength: null, details: null);
            _log.Debug("    -> patient done at stage='{Stage}', served={Served}", stage.Name, completed);
        }
        else
        {
            RouteTo(patient, nextIndex, clock, stages, fel, inService, patientServer, stageWaitMinutes, gate);
        }

        // The freed server immediately pulls the next patient (FIFO queue).
        if (!stage.Queue.IsEmpty)
        {
            var next = stage.Queue.Dequeue();
            _log.Debug("    -> dequeue patient={PatientId}, queueLen={QueueLen}", next.Id, stage.Queue.Count);
            StartService(next, server, stage, clock, fel, inService, patientServer, stageWaitMinutes, gate);
        }
    }

    /// <summary>
    /// Routes a patient to the given next stage index.
    /// </summary>
    /// <param name="patient">The patient that has just finished service.</param>
    /// <param name="nextStageIndex">Destination stage index.</param>
    /// <param name="clock">Current simulation time in minutes.</param>
    /// <param name="stages">All stages in the network.</param>
    /// <param name="fel">Future event list.</param>
    /// <param name="inService">Patient id → patient, for patients currently in service.</param>
    /// <param name="patientServer">Patient id → server, for patients currently in service.</param>
    /// <param name="stageWaitMinutes">Accumulator of wait minutes per stage; credited to the destination.</param>
    /// <param name="gate">Calendar gate, or null for a horizon run; used only to stamp
    /// the recorded wait sample so it can be attributed to an operating session (FR-STAT-9).</param>
    private void RouteTo(
        Patient patient,
        int nextStageIndex,
        double clock,
        Stage[] stages,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes,
        CalendarGate? gate)
    {
        string source = stages[patient.StageIndex].Name;
        var nextStage = stages[nextStageIndex];
        patient.AdvanceToStage(nextStageIndex, clock);
        patient.StageArrivalOrder = ++_observedArrivals[nextStageIndex];
        _log.Debug("    -> routed patient={PatientId} to stage='{Stage}'", patient.Id, nextStage.Name);

        // A busy destination adds one waiting patient, including when an
        // incumbent is displaced. Log the transfer before any service starts.
        int queueAfter = nextStage.Queue.Count + (nextStage.HasIdleServer ? 0 : 1);
        EmitTrace(TraceEventType.Route, clock, patient.Id, nextStage.Name, serverId: null,
            queueAfter, details: $"{source} → {nextStage.Name}");

        if (TryPreempt(patient, nextStage, clock, fel, inService, patientServer, stageWaitMinutes, gate))
            return;

        if (nextStage.HasIdleServer)
        {
            int drawsBefore = _random.DrawCount;
            var server = _serverSelection.SelectIdleServer(nextStage.Servers, _random);
            if (_recordDraws || _rngDrawLog is not null)
                EmitRngDrawIfDrawn(clock, drawsBefore, $"select idle server at {nextStage.Name} → server {server.Id}");
            StartService(patient, server, nextStage, clock, fel, inService, patientServer, stageWaitMinutes, gate);
        }
        else
        {
            nextStage.Queue.Enqueue(patient);
        }
    }

    private int DrawPriority(IReadOnlyList<double> weights, double clock)
    {
        if (weights.Count == 0)
            return 1;
        double draw = _random.NextDouble() * weights.Sum();
        int priority = weights.Count;
        for (int index = 0; index < weights.Count; index++)
        {
            draw -= weights[index];
            if (draw < 0)
            {
                priority = index + 1;
                break;
            }
        }
        if (_rngDrawLog is not null)
            EmitRngDraw(clock, FormattableString.Invariant($"priority draw → priority {priority}"));
        return priority;
    }

    private bool TryPreempt(Patient arriving, Stage stage, double clock, FEL fel,
        Dictionary<int, Patient> inService, Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes, CalendarGate? gate)
    {
        if (stage.Discipline != QueueDiscipline.Preemptive || stage.HasIdleServer)
            return false;

        // Arrival events precede completions at equal timestamps. A server due
        // to finish now will pick from the queue at this same clock; interrupting
        // a different server would introduce an unnecessary interruption.
        if (inService.Values.Any(patient => patient.StageIndex == arriving.StageIndex &&
            _activeEnds[patient.Id].Time == clock))
            return false;

        var victim = inService.Values
            .Where(patient => patient.StageIndex == arriving.StageIndex &&
                patient.Priority > arriving.Priority && _activeEnds[patient.Id].Time > clock)
            .OrderByDescending(patient => patient.Priority)
            .ThenBy(patient => patientServer[patient.Id].Id)
            .FirstOrDefault();
        if (victim is null)
            return false;

        var server = patientServer[victim.Id];
        victim.RemainingService = _activeEnds[victim.Id].Time - clock;
        victim.InterruptedAt = clock;
        victim.Interruptions++;
        _activeEnds.Remove(victim.Id);
        inService.Remove(victim.Id);
        patientServer.Remove(victim.Id);
        CloseSegment(victim.Id, clock);
        server.InterruptService(clock);
        stage.Queue.Enqueue(victim);
        EmitTrace(TraceEventType.Interrupt, clock, victim.Id, stage.Name, server.Id, stage.Queue.Count,
            $"remaining {victim.RemainingService:0.###} min; priority {arriving.Priority} arrival");
        StartService(arriving, server, stage, clock, fel, inService, patientServer, stageWaitMinutes, gate);
        return true;
    }

    private static EventType EndEventTypeForStage(int stageIndex)
    {
        // Stage i completes via the (i+1)-th event type (ReceptionEnd=1, ...).
        return (EventType)(stageIndex + 1);
    }

    private static string ServerStateString(IEnumerable<Stage> stages)
        => string.Join("|", stages.Select(s => string.Join(",", s.Servers.Select(srv => srv.IsBusy ? "busy" : "idle"))));

    /// <summary>
    /// Appends one row to the per-run trace, if a sink is configured.
    /// </summary>
    private void EmitTrace(TraceEventType type, double time, int? patientId, string? stageName, int? serverId, int? queueLength, string? details)
    {
        var row = new TraceEvent(time, type, patientId, stageName, serverId, queueLength, details);
        if (type == TraceEventType.Rng)
            _rngDrawLog?.Add(row);
        _traceSink?.Write(row);
    }

    /// <summary>
    /// Enqueues one event on the Future Event List and appends its enqueue
    /// entry to the CP exposure history when that history is active.
    /// </summary>
    private void EnqueueFel(FEL fel, Event evt)
    {
        fel.Enqueue(evt);
        _felLog?.Add(new FelTraceEntry(evt.Time, "enqueue", evt.Type, evt.PatientId, fel.Count));
    }

    /// <summary>
    /// Draws one inter-arrival time from a configured arrival distribution,
    /// rejecting non-positive samples.
    /// </summary>
    /// <remarks>
    /// A Normal arrival distribution can produce a negative draw, and a negative
    /// inter-arrival time would move the simulation clock backwards. Rejecting and
    /// redrawing truncates the distribution at zero, which is the only physically
    /// meaningful reading; clamping to zero instead would pile up simultaneous
    /// arrivals at a mass point the model never declared. The loop bound guards
    /// against a misparameterised distribution whose mass sits almost entirely at
    /// or below zero; it throws rather than spinning.
    /// </remarks>
    /// <param name="sampler">The configured arrival sampler.</param>
    /// <returns>A strictly positive inter-arrival time in minutes.</returns>
    /// <exception cref="InvalidOperationException">If 1,000 consecutive draws were non-positive or non-finite.</exception>
    private static double NextPositiveArrival(IDistributionSampler sampler)
    {
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            double sample = sampler.NextSample();
            if (sample > 0 && double.IsFinite(sample))
            {
                return sample;
            }
        }

        throw new InvalidOperationException(
            "The arrival distribution produced 1,000 consecutive non-positive samples. " +
            "Its parameters place too much mass at or below zero for a time process.");
    }

    /// <summary>
    /// Appends an RNG row naming the uniform deviate just drawn and what the
    /// engine did with it. Called immediately after the draw, so
    /// <see cref="TraceRandomSource.LastDraw"/>/<see cref="TraceRandomSource.DrawCount"/>
    /// still describe exactly that draw.
    /// </summary>
    /// <param name="clock">Simulation time of the draw.</param>
    /// <param name="description">What the draw produced, e.g. <c>inter-arrival 0.369 min</c>.</param>
    private void EmitRngDraw(double clock, string description)
        => EmitTrace(TraceEventType.Rng, clock, patientId: null, stageName: null, serverId: null, queueLength: null,
            $"draw#{_random.DrawCount} U={_random.LastDraw.ToString("0.####", CultureInfo.InvariantCulture)} → {description}");

    /// <summary>
    /// Appends an RNG row only when a draw was actually consumed, since the
    /// server-selection policy draws just once when several servers are idle and
    /// not at all for the single-idle case (D-017).
    /// </summary>
    /// <param name="clock">Simulation time of the draw.</param>
    /// <param name="drawsBefore">The wrapper's draw counter before the selection call.</param>
    /// <param name="description">What the draw produced, e.g. <c>select idle server at Reception → server 1</c>.</param>
    private void EmitRngDrawIfDrawn(double clock, int drawsBefore, string description)
    {
        if ((_traceSink is not null || _rngDrawLog is not null) && _random.DrawCount > drawsBefore)
            EmitRngDraw(clock, description);
    }

    /// <summary>
    /// Per-run bookkeeping for a calendar-aware simulation (see
    /// <see cref="Run(NetworkTopology, ClinicCalendar, int, int, int?)"/>).
    /// </summary>
    /// <remarks>
    /// Day blocks are <see cref="ClinicCalendar.MinutesPerDay"/> long and start
    /// at each day's arrival window; the admission window is the first
    /// <see cref="ClinicCalendar.OpenDurationMinutes"/> minutes of an open day's
    /// block. The gate deliberately tracks no patient-level state — it only
    /// answers "may this arrival enter?" and "what is the operating-time
    /// denominator so far?", keeping the engine loop free of calendar logic.
    /// </remarks>
    private sealed class CalendarGate
    {
        private readonly ClinicCalendar _calendar;
        private readonly IReadOnlyList<ClinicSession> _sessions;

        private readonly int[] _admittedPerSession;
        private int _notAdmittedArrivals;
        private readonly double?[] _sessionFirstArrival;
        private readonly double[] _sessionLastServiceEnd;

        /// <summary>
        /// Per-stage last service end per operating session (D-193). Separate from
        /// <see cref="_sessionLastServiceEnd"/>, which stays system-wide because the
        /// operating-time denominator is defined on the whole system's last service
        /// end — repurpose it and every recorded utilisation baseline moves.
        /// </summary>
        private readonly double[][] _sessionStageLastServiceEnd;

        /// <summary>
        /// Creates the gate for a run of <paramref name="sessionCount"/>
        /// operating sessions.
        /// </summary>
        /// <param name="calendar">The clinic schedule.</param>
        /// <param name="sessionCount">Number of operating sessions to generate arrivals for.
        /// Closed weekdays between them are stepped over and not counted (FR-SIM-12).</param>
        public CalendarGate(ClinicCalendar calendar, int sessionCount, int stageCount)
        {
            _calendar = calendar;
            _sessions = calendar.EnumerateSessions(sessionCount);
            SessionCount = _sessions.Count;

            // Arrivals stop at the arrival-window end of the LAST operating session,
            // which is not the last block: a 4-session run from Saturday spans five
            // blocks and ends in Wednesday's block (D-199). The run then drains
            // service events only (FR-SIM-6).
            StopTime = CloseTimeForSession(SessionCount - 1);

            _admittedPerSession = new int[SessionCount];
            _sessionFirstArrival = new double?[SessionCount];
            _sessionLastServiceEnd = new double[SessionCount];
            _sessionStageLastServiceEnd = new double[SessionCount][];
            for (var s = 0; s < SessionCount; s++)
            {
                _sessionStageLastServiceEnd[s] = new double[stageCount];
            }

            CurrentSessionIndex = 0;
        }

        /// <summary>Number of operating sessions the run covers.</summary>
        public int SessionCount { get; }

        /// <summary>The resolved operating sessions, in order.</summary>
        public IReadOnlyList<ClinicSession> Sessions => _sessions;

        /// <summary>Clock time after which no further arrivals are scheduled.</summary>
        public double StopTime { get; }

        /// <summary>
        /// The operating session the clock is currently inside. Work that runs past
        /// midnight, or across a closed day, stays attributed to the session that
        /// produced it rather than to a session that never opened.
        /// </summary>
        public int CurrentSessionIndex { get; private set; }

        /// <summary>
        /// Every admitted arrival so far in the current operating session.
        /// </summary>
        public int AdmittedThisSession { get; private set; }

        /// <summary>
        /// The instant arrivals close for the given operating session: the end of
        /// that day's arrival window (D-191).
        /// </summary>
        /// <param name="sessionIndex">Zero-based session index — the position in
        /// <see cref="Sessions"/>, <i>not</i> a block index.</param>
        /// <returns>Clock time at which that session's arrivals stop.</returns>
        public double CloseTimeForSession(int sessionIndex)
            => _sessions[sessionIndex].BlockIndex * ClinicCalendar.MinutesPerDay + _calendar.OpenDurationMinutes;

        /// <summary>
        /// Minutes from a session's close of arrivals to that session's last service
        /// end — the time taken to clear the backlog left at the close (D-191).
        /// </summary>
        /// <param name="sessionIndex">Zero-based session index.</param>
        /// <returns>Drain time in minutes; 0 when the session had nothing to drain.</returns>
        public double DrainMinutesForSession(int sessionIndex)
            => Math.Max(0.0, _sessionLastServiceEnd[sessionIndex] - CloseTimeForSession(sessionIndex));

        /// <summary>Admitted arrivals per operating session over the whole run.</summary>
        public int[] AdmittedPerSession => _admittedPerSession;

        /// <summary>
        /// Arrivals generated and refused over the whole run (FR-STAT-10): the
        /// arrival fell outside an open-day arrival window.
        /// </summary>
        public int NotAdmittedArrivals => _notAdmittedArrivals;

        /// <summary>Records one generated arrival that the calendar gate refused.</summary>
        public void NoteNotAdmitted() => _notAdmittedArrivals++;

        /// <summary>
        /// Switches the session bookkeeping to the last session whose block the
        /// clock has reached. The clock is monotonic, so the cursor only ever
        /// moves forward, and a closed block never advances it — that is what
        /// keeps a session's counters (and its drain) intact across the overnight
        /// and closed-day gap instead of attributing them to a session that
        /// never opened.
        /// </summary>
        /// <param name="clock">The current simulation clock.</param>
        public void AdvanceTo(double clock)
        {
            int absoluteBlock = (int)(clock / ClinicCalendar.MinutesPerDay);
            int previous = CurrentSessionIndex;
            while (CurrentSessionIndex + 1 < SessionCount
                   && _sessions[CurrentSessionIndex + 1].BlockIndex <= absoluteBlock)
            {
                CurrentSessionIndex++;
            }

            if (CurrentSessionIndex != previous)
            {
                AdmittedThisSession = 0;
            }
        }

        /// <summary>
        /// Whether <paramref name="clock"/> falls inside an open-day arrival
        /// window.
        /// </summary>
        /// <remarks>
        /// Nobody walks in when the clinic is shut (D-190).
        /// </remarks>
        /// <param name="clock">The arrival's simulation time.</param>
        /// <returns>True when the clinic is taking arrivals at that time.</returns>
        public bool IsInWindow(double clock) => _calendar.IsInArrivalWindow(clock);

        /// <summary>
        /// Attempts to admit an arrival at <paramref name="clock"/>.
        /// </summary>
        /// <param name="clock">The arrival's simulation time.</param>
        /// <returns>True if the arrival is inside an open-day window; false
        /// (gated out) otherwise.</returns>
        public bool TryAdmit(double clock)
        {
            if (!_calendar.IsInArrivalWindow(clock))
                return false;

            AdmittedThisSession++;
            _admittedPerSession[CurrentSessionIndex]++;
            _sessionFirstArrival[CurrentSessionIndex] ??= clock;
            return true;
        }

        /// <summary>
        /// Records a service-completion time for the current operating session,
        /// keeping that session's last service end monotonic.
        /// </summary>
        /// <param name="clock">The completion's simulation time.</param>
        public void NoteServiceEnd(double clock, int stageIndex)
        {
            var session = CurrentSessionIndex;
            _sessionLastServiceEnd[session] = Math.Max(_sessionLastServiceEnd[session], clock);
            var perStage = _sessionStageLastServiceEnd[session];
            perStage[stageIndex] = Math.Max(perStage[stageIndex], clock);
        }

        /// <summary>
        /// Drain for ONE stage in ONE session: that stage's last service end minus
        /// that session's close, clamped at zero (D-193). The system-wide
        /// <see cref="DrainMinutesForSession(int)"/> is the max across stages, which
        /// is the right figure for "how long until the clinic is empty" and the wrong
        /// one for "how long was this stage still working".
        /// </summary>
        public double DrainMinutesForSession(int sessionIndex, int stageIndex)
            => Math.Max(0.0, _sessionStageLastServiceEnd[sessionIndex][stageIndex] - CloseTimeForSession(sessionIndex));

        /// <summary>
        /// The operating session a given clock time belongs to, resolved from the
        /// session list rather than from the incremental cursor (FR-STAT-9).
        /// </summary>
        /// <remarks>
        /// This is the same rule <see cref="AdvanceTo"/> applies — the last session
        /// whose block the clock has reached — written as a pure lookup so the
        /// projection can attribute a recorded sample to a session after the fact.
        /// Times before the first block and after the last clamp to the first and
        /// last session respectively, which is what keeps trailing drain on the
        /// session that produced it.
        /// </remarks>
        /// <param name="time">Simulation clock minutes to attribute.</param>
        /// <returns>Zero-based session index.</returns>
        public int SessionIndexAt(double time)
        {
            double block = time / ClinicCalendar.MinutesPerDay;
            int session = 0;
            for (int s = 0; s < SessionCount; s++)
            {
                if (_sessions[s].BlockIndex <= block)
                    session = s;
                else
                    break; // sessions are in increasing block order
            }
            return session;
        }

        /// <summary>
        /// Operating minutes inside ONE operating session: first admitted arrival to
        /// that session's last service end (FR-STAT-9).
        /// </summary>
        /// <remarks>
        /// The per-session form of the <see cref="OperatingTimeMinutes"/> denominator,
        /// so a per-session queue-length mean is never diluted by an overnight gap or
        /// a closed day. 0 when the session admitted nobody — there is no interval to
        /// measure, and the caller reports the mean as absent rather than 0.0.
        /// </remarks>
        /// <param name="sessionIndex">Zero-based session index.</param>
        /// <returns>Operating minutes in that session.</returns>
        public double OperatingTimeMinutesForSession(int sessionIndex)
            => _sessionFirstArrival[sessionIndex] is { } firstArrival
                ? _sessionLastServiceEnd[sessionIndex] - firstArrival
                : 0;

        /// <summary>
        /// Operating-time denominator: summed per operating session (first admitted
        /// arrival to last service end), never diluted by overnight gaps or by
        /// closed days that no session ever opened (D-018).
        /// </summary>
        public double OperatingTimeMinutes
        {
            get
            {
                double sum = 0;
                for (int s = 0; s < SessionCount; s++)
                    sum += OperatingTimeMinutesForSession(s);
                return sum;
            }
        }
    }
}