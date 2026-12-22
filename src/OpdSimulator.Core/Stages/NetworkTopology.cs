namespace OpdSimulator.Core.Stages;

using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;

/// <summary>
/// Configuration of the serial multi-stage network the engine simulates.
/// </summary>
/// <remarks>
/// <para>
/// A topology is an ordered list of <see cref="StageSpec"/>s plus the external
/// arrival rate λ₀ and one optional probabilistic exit. For the real clinic
/// (CONTEXT §1.2/there) the stages are Reception → Screening → Doctor, with a
/// probability <c>p_exit</c> of leaving the system after Screening
/// (FR-SIM-3). Any other stage always forwards to the next stage, and the last
/// stage always exits.
/// </para>
/// <para>
/// Effective per-stage arrival rates follow D-007: λ_reception = λ₀,
/// λ_screening = λ₀, and λ_doctor = λ₀·(1 − p_exit).
/// <see cref="Validate"/> refuses the whole run if any stage has ρᵢ ≥ 1
/// (FR-VAL-1).
/// </para>
/// </remarks>
public sealed class NetworkTopology
{
    private readonly StageSpec[] _stageSpecs;

    /// <summary>Optional relative class weights (priority 1 first); empty disables assignment.</summary>
    public IReadOnlyList<double> PriorityWeights { get; init; } = Array.Empty<double>();

    /// <summary>
    /// Creates a serial network configuration.
    /// </summary>
    /// <param name="arrivalRate">External arrival rate λ₀ at the first stage (patients per minute).</param>
    /// <param name="stageSpecs">Ordered stage descriptions, first stage first.</param>
    /// <param name="exitStageIndex">Zero-based index of the stage after which patients may exit
    /// probabilistically (Screening = 1); −1 for no probabilistic exit.</param>
    /// <param name="exitProbability">Probability p_exit that a patient leaves after the exit stage,
    /// in [0, 1). Ignored when <paramref name="exitStageIndex"/> is −1.</param>
    /// <param name="screeningArrivalCap">Maximum admitted rate into
    /// <paramref name="screeningCapStageIndex"/> in patients per minute — the daily cap
    /// divided by the session length. null for no cap (D-190).</param>
    /// <param name="screeningCapStageIndex">Index of the stage the admitted-load cap applies
    /// to. −1 when no cap is configured.</param>
    public NetworkTopology(
        double arrivalRate,
        IReadOnlyList<StageSpec> stageSpecs,
        int exitStageIndex = -1,
        double exitProbability = 0.0,
        double? screeningArrivalCap = null,
        int screeningCapStageIndex = -1,
        DistributionSpec? arrivalDistribution = null)
    {
        if (arrivalRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(arrivalRate), arrivalRate, "Arrival rate λ must be strictly positive.");
        if (stageSpecs is null || stageSpecs.Count is < 1 or > 3)
            throw new ArgumentException("A network must contain between one and three stages.", nameof(stageSpecs));
        if (exitProbability < 0.0 || exitProbability >= 1.0)
            throw new ArgumentOutOfRangeException(nameof(exitProbability), exitProbability, "Exit probability must be in [0, 1).");
        if (exitProbability > 0.0 && (exitStageIndex < 0 || exitStageIndex >= stageSpecs.Count))
            throw new ArgumentOutOfRangeException(nameof(exitStageIndex), exitStageIndex, "The exit stage must exist inside the stage list.");

        ArrivalRate = arrivalRate;
        _stageSpecs = stageSpecs.ToArray();
        ExitStageIndex = exitProbability > 0.0 ? exitStageIndex : -1;
        ExitProbability = exitProbability;

        // Admitted-load cap (D-190). A cap is meaningless without a stage to apply
        // it to and without a positive rate, so both are checked together rather
        // than letting a null rate fall through and quietly disable the cap.
        if (screeningArrivalCap is { } cap && !(cap > 0))
            throw new ArgumentOutOfRangeException(nameof(screeningArrivalCap), cap, "The admitted-load cap must be strictly positive.");
        if (screeningArrivalCap is not null && (screeningCapStageIndex < 0 || screeningCapStageIndex >= stageSpecs.Count))
            throw new ArgumentOutOfRangeException(nameof(screeningCapStageIndex), screeningCapStageIndex, "The capped stage must exist inside the stage list.");
        if (screeningArrivalCap is null && screeningCapStageIndex != -1)
            throw new ArgumentException("A capped stage index was supplied without a cap rate.", nameof(screeningCapStageIndex));

        ScreeningArrivalCap = screeningArrivalCap;
        ScreeningCapStageIndex = screeningArrivalCap is not null ? screeningCapStageIndex : -1;

        // Arrival process (D-211). Null keeps the classic Poisson process, which is
        // what every pre-8V caller means and what the M/M/c model assumes.
        //
        // A supplied spec must describe the SAME rate the topology was built with.
        // The engine samples from the spec while the stability check, the reported
        // λ and the analytical models all read ArrivalRate; a mismatch would let the
        // run validate one model while simulating another (the failure mode D-147
        // guards on the service side). DistributionSpecOperations.WithMean is the
        // supported way to reconcile a fitted shape with a resolved rate.
        if (arrivalDistribution is not null)
        {
            if (!(arrivalDistribution.Mean > 0))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(arrivalDistribution),
                    arrivalDistribution.Mean,
                    "Arrival distribution mean must be strictly positive.");
            }

            double impliedRate = 1.0 / arrivalDistribution.Mean;
            double tolerance = 1e-9 * Math.Abs(arrivalRate);
            if (Math.Abs(impliedRate - arrivalRate) > tolerance)
            {
                throw new ArgumentException(
                    $"Arrival distribution mean ({arrivalDistribution.Mean:0.######} min) implies a rate of " +
                    $"{impliedRate:0.######} per minute, but the topology arrival rate is {arrivalRate:0.######}. " +
                    "Use DistributionSpecOperations.WithMean to reconcile them before constructing the topology.",
                    nameof(arrivalDistribution));
            }
        }

        ArrivalDistribution = arrivalDistribution;
    }
    /// <summary>External arrival rate λ₀ at the first stage (patients per minute).</summary>
    public double ArrivalRate { get; }

    /// <summary>
    /// The configured inter-arrival distribution, or null for the classic
    /// exponential (Poisson) arrival process (D-211).
    /// </summary>
    /// <remarks>
    /// Null is not "unknown": it is the M/M/c arrival assumption, and the engine
    /// then uses the legacy <c>ExponentialSampler</c> path so every pre-8V run
    /// keeps its exact draw sequence (D-054).
    /// </remarks>
    public DistributionSpec? ArrivalDistribution { get; }

    /// <summary>
    /// The distribution the engine actually samples inter-arrival times from.
    /// </summary>
    /// <remarks>
    /// Falls back to Exponential with mean <c>1/λ₀</c>, so a caller that never
    /// configured an arrival process still gets a concrete spec for the analytical
    /// layer and for the widgets that describe the run.
    /// </remarks>
    public DistributionSpec EffectiveArrivalDistribution =>
        ArrivalDistribution
        ?? new DistributionSpec(DistributionFamily.Exponential, 1.0 / ArrivalRate);

    /// <summary>Ordered stage descriptions, first stage first.</summary>
    public IReadOnlyList<StageSpec> StageSpecs => _stageSpecs;

    /// <summary>Index of the stage after which patients may exit, or −1 for none.</summary>
    public int ExitStageIndex { get; }

    /// <summary>Probability p_exit of leaving after the exit stage.</summary>
    public double ExitProbability { get; }

    /// <summary>
    /// Maximum admitted rate into <see cref="ScreeningCapStageIndex"/> in patients
    /// per minute, or null when no admitted-load cap is configured (D-190).
    /// </summary>
    /// <remarks>
    /// Set from the daily cap divided by the session length, so the two can never
    /// disagree. When present, <see cref="EffectiveArrivalRate"/> returns the rate a
    /// stage will actually see rather than the rate demand would place on it, which
    /// is what the stability check and the reported metrics both need.
    /// </remarks>
    public double? ScreeningArrivalCap { get; }

    /// <summary>
    /// Index of the stage the admitted-load cap applies to, or −1 when no cap is
    /// configured (D-190).
    /// </summary>
    public int ScreeningCapStageIndex { get; }

    /// <summary>
    /// Inflow rate λᵢ at the given stage (D-007): the external rate propagated
    /// through every earlier stage, with the exit probability at the exit stage.
    /// </summary>
    /// <param name="stageIndex">Zero-based index of the stage.</param>
    /// <returns>λᵢ in patients per minute.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If the index is outside the topology.</exception>
    public double EffectiveArrivalRate(int stageIndex)
        => ComputeArrivalRate(stageIndex, applyCap: true);

    /// <summary>
    /// The inflow a stage would see with no admitted-load cap applied — the rate
    /// demand places on it before the cap turns patients away (D-190).
    /// </summary>
    /// <remarks>
    /// Reported alongside the capped rate when a run is refused, so the user can see
    /// how much of the overload the cap is absorbing rather than only the remainder.
    /// </remarks>
    /// <param name="stageIndex">Zero-based index of the stage.</param>
    /// <returns>Uncapped λᵢ in patients per minute.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If the index is outside the topology.</exception>
    public double OfferedArrivalRate(int stageIndex)
        => ComputeArrivalRate(stageIndex, applyCap: false);

    private double ComputeArrivalRate(int stageIndex, bool applyCap)
    {
        if (stageIndex < 0 || stageIndex >= _stageSpecs.Length)
            throw new ArgumentOutOfRangeException(nameof(stageIndex), stageIndex, "Stage index outside the topology.");

        double[] mass = new double[_stageSpecs.Length];
        mass[0] = 1.0;

        for (int i = 0; i <= stageIndex; i++)
        {
            // Read the incoming mass without mutating mass[i]: the rate we return
            // is the flow INTO stage i, so i's own routing decision must not
            // reduce it.
            double incoming = mass[i];

            if (i == ExitStageIndex)
            {
                // The exit share leaves the system and contributes nothing downstream.
                double forwarded = incoming * (1.0 - ExitProbability);
                if (i + 1 < mass.Length)
                    mass[i + 1] += forwarded;
            }
            else if (i + 1 < mass.Length)
            {
                mass[i + 1] += incoming;
            }
        }

        // Admitted-load cap (D-190). A daily cap of N over a session of T minutes
        // admits at most N/T per minute, so the capped inflow is clamped here and
        // every downstream stage inherits the reduction.
        if (applyCap && ScreeningArrivalCap is { } capRate && stageIndex >= ScreeningCapStageIndex)
        {
            double capMass = capRate / ArrivalRate;
            double offered = mass[ScreeningCapStageIndex];
            if (offered > capMass && offered > 0)
            {
                double admittedShare = capMass / offered;
                for (int j = ScreeningCapStageIndex + 1; j <= stageIndex; j++)
                    mass[j] *= admittedShare;
                mass[ScreeningCapStageIndex] = capMass;
            }
        }

        return ArrivalRate * mass[stageIndex];
    }

    /// <summary>
    /// Traffic intensity ρᵢ = λᵢ/(cᵢ·μᵢ) at the given stage.
    /// </summary>
    /// <param name="stageIndex">Zero-based index of the stage.</param>
    /// <returns>The stage's per-stage ρ.</returns>
    public double RhoFor(int stageIndex)
    {
        if (stageIndex < 0 || stageIndex >= _stageSpecs.Length)
            throw new ArgumentOutOfRangeException(nameof(stageIndex), stageIndex, "Stage index outside the topology.");

        var spec = _stageSpecs[stageIndex];
        return EffectiveArrivalRate(stageIndex) / (spec.ServerCount * spec.ServiceRate);
    }

    /// <summary>
    /// Builds a fresh runtime <see cref="Stage"/> for the given index. Called
    /// once per run so per-run queue/server state never leaks across runs.
    /// </summary>
    /// <param name="stageIndex">Zero-based index of the stage.</param>
    /// <returns>Fresh runtime stage state carrying the derived λᵢ.</returns>
    public Stage CreateStage(int stageIndex)
        => new(_stageSpecs[stageIndex], EffectiveArrivalRate(stageIndex));

    /// <summary>
    /// Validates the topology, refusing to run when any stage has ρᵢ ≥ 1.
    /// </summary>
    /// <exception cref="UnstableSystemException">
    /// If at least one stage is unstable — the message lists every unstable stage
    /// with its λᵢ, cᵢ, μᵢ and ρᵢ so the caller can report exactly what overloads
    /// (FR-VAL-1).
    /// </exception>
    public void Validate()
    {
        if (PriorityWeights.Count > 10 || PriorityWeights.Any(weight => !double.IsFinite(weight) || weight < 0)
            || (PriorityWeights.Count > 0 && !(PriorityWeights.Sum() > 0 && double.IsFinite(PriorityWeights.Sum()))))
            throw new ArgumentException("Priority weights must contain one to ten nonnegative finite values with positive total.");
        if (_stageSpecs.Any(stage => !Enum.IsDefined(stage.Discipline)))
            throw new ArgumentException("Unsupported queue discipline.");
        var unstable = new List<UnstableStage>();
        for (int i = 0; i < _stageSpecs.Length; i++)
        {
            double rho = RhoFor(i);
            if (rho >= 1.0)
                unstable.Add(new UnstableStage(
                    _stageSpecs[i].Name, EffectiveArrivalRate(i), _stageSpecs[i].ServerCount, _stageSpecs[i].ServiceRate, rho,
                    ScreeningArrivalCap is null ? null : OfferedArrivalRate(i),
                    ScreeningArrivalCap));
        }

        if (unstable.Count > 0)
            throw new UnstableSystemException(unstable);
    }

    /// <summary>
    /// Convenience factory for the classic single-stage model (the Milestone-1
    /// configuration): one stage, no probabilistic exit.
    /// </summary>
    /// <param name="arrivalRate">Arrival rate λ (patients per minute).</param>
    /// <param name="serviceRate">Service rate per server μ (patients per minute).</param>
    /// <param name="serverCount">Number of parallel servers c at the stage.</param>
    /// <param name="stageName">Human-readable stage name.</param>
    /// <param name="arrivalDistribution">Inter-arrival distribution, or null for exponential with mean 1/λ.</param>
    /// <returns>A single-stage topology with the given parameters.</returns>
    public static NetworkTopology CreateSingleStage(
        double arrivalRate,
        double serviceRate,
        int serverCount,
        string stageName,
        DistributionSpec? arrivalDistribution = null)
        => new(
            arrivalRate,
            new[] { new StageSpec(stageName, serverCount, serviceRate) },
            arrivalDistribution: arrivalDistribution);
}