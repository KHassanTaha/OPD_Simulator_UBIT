namespace OpdSimulator.Core.Engine;

using System.Globalization;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Events;
using OpdSimulator.Core.Patients;
using OpdSimulator.Core.Queues;
using OpdSimulator.Core.Servers;
using OpdSimulator.Core.Stages;
using OpdSimulator.Core.Trace;
using Serilog;
/// <summary>Generates the Poisson CP cutoff count, then drains the future event list.</summary>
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

    // Per-run chart samples (FR-UI-4 P2): waiting-time histograms and the
    // queue-length-over-time lines. Recorded only while a run is active, then
    // handed into StageMetrics and released so a later run starts clean.
    private List<WaitSample>[]? _stageWaitSamples;
    private List<WaitSample>[]? _stageUnfinishedWaitSamples;
    private List<QueueSample>[]? _stageQueueSeries;
    private List<BusySample>[]? _stageBusySeries;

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
    /// <param name="config">The run configuration (λ, μ, c, seed).</param>
    /// <param name="random">The random source (must support seeding for reproducibility).</param>
    /// <param name="log">Serilog logger for the event trace.</param>
    public Engine(EngineConfig config, IRandomSource random, ILogger log)
        : this(random, log)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public SimulationResult Run()
    {
        if (_config is null)
            throw new InvalidOperationException("No single-stage configuration was supplied; run a NetworkTopology instead.");

        _config.Validate(); // throws UnstableSystemException when ρ ≥ 1 (FR-VAL-1)

        var topology = NetworkTopology.CreateSingleStage(
            _config.ArrivalRate, _config.ServiceRate, _config.ServerCount, _config.StageName);

        return RunCp(topology, _config.Seed, _config.TraceSink);
    }

    /// <summary>Generate exactly the CP cutoff count, then drain the FEL without a time horizon.</summary>
    public SimulationResult RunCp(NetworkTopology topology, int? seed = null, ITraceSink? traceSink = null)
    {
        var cp = new PoissonLimit(topology.ArrivalRate);
        _random.Capture = cp.Uniforms;
        try
        {
            return RunCore(topology, seed ?? SeededRandomSource.NewSeed(), traceSink, cp);
        }
        finally
        {
            _random.Capture = null;
        }
    }

    private double DrawGap(double rate) => _legacyInterarrivalSampler is not null
        ? _legacyInterarrivalSampler.Sample(rate)
        : NextPositiveArrival(_arrivalSampler!);

    private SimulationResult RunCore(NetworkTopology topology, int seed, ITraceSink? traceSink, PoissonLimit cp)
    {
        // Stability check first: refuses with every unstable stage listed
        // (FR-VAL-1). The RNG is seeded only after the check, so a refusal
        // never consumes draws.
        topology.Validate();


        // Per-run trace target; null means no tracing for this run. Seeding the
        // wrapper resets its draw counter, so draw numbers always start at #1.
        _traceSink = traceSink is { RecordsEvents: true } ? traceSink : null;
        _recordDraws = _traceSink?.RecordsDraws == true;
        _random.SetSeed(seed);
        if (_recordDraws)
            EmitTrace(TraceEventType.Rng, 0, null, null, null, null, $"seed={seed}");
        _log.Information("CP simulation: λ={Rate}, patients={Count}, seed={Seed}", topology.ArrivalRate, cp.Count, seed);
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
        _legacyInterarrivalSampler = topology.ArrivalDistribution is null
            ? new ExponentialSampler(_random)
            : null;
        _arrivalSampler = topology.ArrivalDistribution is null
            ? null
            : DistributionSamplerFactory.Create(topology.EffectiveArrivalDistribution, _random);

        _activeEnds.Clear();
        _admitted.Clear();
        _intervals.Clear();
        _openSegments.Clear();
        _exits.Clear();
        _observedArrivals = new int[stages.Length];
        _completedService = new double[stages.Length];
        _completedSojourn = new double[stages.Length];
        var fel = new FEL
        {
            Changed = (add, item, pending) => cp.Changes.Add(new(add, item, pending))
        };

        var inService = new Dictionary<int, Patient>();          // patientId -> patient being served
        var patientServer = new Dictionary<int, Server>();       // patientId -> server serving them

        double clock = 0;
        var areaUnderQueue = new double[stages.Length];          // time-integrated queue length per stage (§4 statistics)
        var lastMetricTime = new double[stages.Length];
        var stageWaitMinutes = new double[stages.Length];        // total wait accumulated at each stage
        double totalSystemMinutes = 0;                           // whole-journey times of completed patients
        int completed = 0;
        int nextPatientId = 1;

        // Chart-sample buffers, released into StageMetrics at the end.
        _stageWaitSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<WaitSample>()).ToArray();
        // Censored waits of patients still queued when the run stops (D-224).
        // Kept separate so a made-up censored value never reaches the average
        // wait; only the histogram consumes this buffer.
        _stageUnfinishedWaitSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<WaitSample>()).ToArray();
        _stageQueueSeries = Enumerable.Range(0, stages.Length).Select(_ => new List<QueueSample>()).ToArray();
        _stageBusySeries = Enumerable.Range(0, stages.Length).Select(_ => new List<BusySample>()).ToArray();
        // Generated-value buffers (Phase 8A): one inter-arrival list and one
        // service-time list per stage. Always retained, released after the run.
        _generatedInterArrivals = new List<double>();
        _generatedServiceSamples = Enumerable.Range(0, stages.Length).Select(_ => new List<double>()).ToList();

        _random.Context = (nextPatientId, "Arrival gap", null);
        double first = DrawGap(topology.ArrivalRate);
        if (_recordDraws) EmitRngDrawIfDrawn(0, 0, FormattableString.Invariant($"first arrival gap {first:0.###} min"));
        _generatedInterArrivals.Add(first);
        fel.Enqueue(new Event(first, EventType.Arrival, nextPatientId));
        while (fel.Count > 0)
        {
            Event evt = fel.Dequeue();
            // An interrupted completion is stale, even if the patient is now
            // receiving service again. Ignore it before advancing simulated time.
            if (evt.Type != EventType.Arrival &&
                (!_activeEnds.TryGetValue(evt.PatientId, out var active) || !ReferenceEquals(active, evt)))
                continue;
            clock = evt.Time;
            // Time-weighted queue length: each stage's queue sampled throughout
            // the interval [lastMetricTime, clock] held its previous length.
            for (int i = 0; i < stages.Length; i++)
            {
                double elapsed = clock - lastMetricTime[i];
                areaUnderQueue[i] += stages[i].Queue.Count * elapsed;
                lastMetricTime[i] = clock;
            }

            if (_log.IsEnabled(Serilog.Events.LogEventLevel.Debug))
            {
                _log.Debug("t={Clock:0.###} {Type} patient={PatientId} queueLen={QueueLen} stageQueues=[{StageQueueLens}] servers=[{ServerStates}]",
                    clock, evt.Type, evt.PatientId, stages[0].Queue.Count,
                    string.Join(",", stages.Select(s => s.Queue.Count)), ServerStateString(stages));
            }

            switch (evt.Type)
            {
                case EventType.Arrival:
                    HandleArrival(evt, clock, topology, stages, topology.ArrivalRate, fel,
                        inService, patientServer, ref nextPatientId, stageWaitMinutes,
                        cp.Count);
                    break;

                case EventType.ReceptionEnd:
                case EventType.ScreeningEnd:
                case EventType.DoctorEnd:
                    HandleServiceEnd(evt, clock, stages, topology, fel, inService, patientServer,
                        stageWaitMinutes, ref totalSystemMinutes, ref completed);
                    break;

                default:
                    // The five event types above are the only ones the engine can
                    // schedule; anything else indicates an internal bug.
                    throw new InvalidOperationException($"Event type {evt.Type} is not supported by the engine.");
            }
            for (int i = 0; i < stages.Length; i++)
            {
                _stageQueueSeries![i].Add(new QueueSample(clock, stages[i].Queue.Count));
                _stageBusySeries![i].Add(new BusySample(
                    clock, stages[i].Servers.Count(server => server.IsBusy)));
            }
        }
        if (!fel.IsEmpty || completed != cp.Count || _exits.Count != completed)
            throw new InvalidOperationException("The CP run did not drain all scheduled patients.");
        double operatingTime = clock;

        var stageMetrics = stages.Select((stage, i) =>
        {
            var perServerUtil = stage.Servers
                .Select(s => s.Utilisation(operatingTime)) // asserts 0 ≤ util ≤ 1 (FR-VAL-2)
                .ToArray();
            int servedHere = stage.Servers.Sum(s => s.PatientsServed);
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
            };
        }).ToArray();
        // Release the per-run buffers; a later run allocates fresh ones.
        var generatedInterArrivals = _generatedInterArrivals!;
        var generatedServiceSamplesByStage = _generatedServiceSamples!
            .Select(samples => (IReadOnlyList<double>)samples)
            .ToList();
        _stageWaitSamples = null;
        _stageUnfinishedWaitSamples = null;
        _stageQueueSeries = null;
        _stageBusySeries = null;
        _generatedInterArrivals = null;
        _generatedServiceSamples = null;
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
                false, patient.TotalWait, patient.Interruptions)).OrderBy(patient => patient.PatientId).ToArray(),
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
            Cp = cp,
            StageMetrics = stageMetrics,
            GeneratedInterArrivalSamples = generatedInterArrivals,
            GeneratedServiceSamplesByStage = generatedServiceSamplesByStage,
        };
    }

    private void HandleArrival(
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
        int patientLimit)
    {
        var stage = stages[0];

        _random.Context = (evt.PatientId, "Priority", null);
        int priority = DrawPriority(topology.PriorityWeights);

        var patient = new Patient(evt.PatientId, clock, stageIndex: 0) { Priority = priority };
        _admitted.Add(patient);
        patient.StageArrivalOrder = ++_observedArrivals[0];

        // Arrival row: the arriving patient is present in the stage whether
        // they are queued or served at once, so q = queue + 1.
        EmitTrace(TraceEventType.Arrival, clock, patient.Id, stage.Name, serverId: null, stage.Queue.Count + 1, details: topology.PriorityWeights.Count > 0 ? $"priority {patient.Priority}" : null);

        if (TryPreempt(patient, stage, clock, fel, inService, patientServer, stageWaitMinutes))
        {
            // The arrival starts on the interrupted server.
        }
        else if (stage.HasIdleServer)
        {
            int drawsBefore = _random.DrawCount;
            _random.Context = (patient.Id, "Server", stage.Name);
            var server = _serverSelection.SelectIdleServer(stage.Servers, _random);
            if (_recordDraws) EmitRngDrawIfDrawn(clock, drawsBefore, $"select idle server at {stage.Name} → server {server.Id}");
            StartService(patient, server, stage, clock, fel, inService, patientServer, stageWaitMinutes);
        }
        else
        {
            stage.Queue.Enqueue(patient);
            _log.Debug("    -> queued patient={PatientId}, queueLen={QueueLen}", patient.Id, stage.Queue.Count);
        }
        if (nextPatientId == patientLimit)
            return;

        _random.Context = (nextPatientId + 1, "Arrival gap", null);
        double interArrival = DrawGap(arrivalRate);
        double nextArrivalTime = clock + interArrival;
        _log.Debug("    -> inter-arrival draw={Draw:0.####} min, next arrival t={Time:0.###}",
            interArrival, nextArrivalTime);
        if (_recordDraws) EmitRngDraw(clock, FormattableString.Invariant(
            $"inter-arrival {interArrival:0.000} min (next arrival at t={nextArrivalTime:0.000})"));

            _generatedInterArrivals!.Add(interArrival);
            nextPatientId++;
            fel.Enqueue(new Event(nextArrivalTime, EventType.Arrival, nextPatientId));
    }

    private void StartService(
        Patient patient,
        Server server,
        Stage stage,
        double clock,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes)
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
        _random.Context = (patient.Id, "Service", stage.Name);
        double serviceTime = patient.RemainingService ?? _serviceSamplers![patient.StageIndex].NextSample();
        patient.RemainingService = null;
        if (!resuming)
            _generatedServiceSamples![patient.StageIndex].Add(serviceTime); // Phase 8A: retain the drawn service time per stage
        if (_recordDraws && !resuming) EmitRngDraw(clock, FormattableString.Invariant(
            $"service time {serviceTime:0.000} min at {stage.Name} s{server.Id} (end at t={clock + serviceTime:0.000})"));
        _log.Debug("    -> service start server={ServerId}, service-time draw={Draw:0.####} min, end t={Time:0.###}",
            server.Id, serviceTime, clock + serviceTime);

        var completion = new Event(clock + serviceTime, EndEventTypeForStage(patient.StageIndex), patient.Id);
        _activeEnds[patient.Id] = completion;
        fel.Enqueue(completion);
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
        ref int completed)
    {
        var patient = inService[evt.PatientId];
        var server = patientServer[evt.PatientId];
        var stage = stages[patient.StageIndex];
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
        // Default flow: the next stage, and the last stage exits.
        int nextIndex = patient.StageIndex + 1;
        bool exits = nextIndex >= stages.Length;

        // Probabilistic exit after the exit stage (FR-SIM-3): draw U against p_exit.
        if (!exits && patient.StageIndex == topology.ExitStageIndex)
        {
            _random.Context = (patient.Id, "Routing", stage.Name);
            double u = _random.NextDouble();
            bool leaves = u < topology.ExitProbability;
            if (_recordDraws) EmitRngDraw(clock, FormattableString.Invariant(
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
            RouteTo(patient, nextIndex, clock, stages, fel, inService, patientServer, stageWaitMinutes);
        }

        // The freed server immediately pulls the next patient (FIFO queue).
        if (!stage.Queue.IsEmpty)
        {
            var next = stage.Queue.Dequeue();
            _log.Debug("    -> dequeue patient={PatientId}, queueLen={QueueLen}", next.Id, stage.Queue.Count);
            StartService(next, server, stage, clock, fel, inService, patientServer, stageWaitMinutes);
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
    private void RouteTo(
        Patient patient,
        int nextStageIndex,
        double clock,
        Stage[] stages,
        FEL fel,
        Dictionary<int, Patient> inService,
        Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes)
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

        if (TryPreempt(patient, nextStage, clock, fel, inService, patientServer, stageWaitMinutes))
            return;

        if (nextStage.HasIdleServer)
        {
            int drawsBefore = _random.DrawCount;
            _random.Context = (patient.Id, "Server", nextStage.Name);
            var server = _serverSelection.SelectIdleServer(nextStage.Servers, _random);
            if (_recordDraws) EmitRngDrawIfDrawn(clock, drawsBefore, $"select idle server at {nextStage.Name} → server {server.Id}");
            StartService(patient, server, nextStage, clock, fel, inService, patientServer, stageWaitMinutes);
        }
        else
        {
            nextStage.Queue.Enqueue(patient);
        }
    }

    private int DrawPriority(IReadOnlyList<double> weights)
    {
        if (weights.Count == 0)
            return 1;
        double draw = _random.NextDouble() * weights.Sum();
        for (int index = 0; index < weights.Count; index++)
        {
            draw -= weights[index];
            if (draw < 0)
                return index + 1;
        }
        return weights.Count;
    }

    private bool TryPreempt(Patient arriving, Stage stage, double clock, FEL fel,
        Dictionary<int, Patient> inService, Dictionary<int, Server> patientServer,
        double[] stageWaitMinutes)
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
        StartService(arriving, server, stage, clock, fel, inService, patientServer, stageWaitMinutes);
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
        => _traceSink?.Write(new TraceEvent(time, type, patientId, stageName, serverId, queueLength, details));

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
        if (_traceSink is not null && _random.DrawCount > drawsBefore)
            EmitRngDraw(clock, description);
    }
}
