# Arrival Generation Methods: Current Implementation and Required Changes

**Date:** 2026-12-26  
**Scope:** Analysis only. No production code has been changed for this topic yet.  
**Context:** M/M/1, single stage, rate-wise input, time unit minutes, custom Diagnostic trace horizon of 10,000 minutes, example `λ = 2.89`, `μ = 0.7`.

---

## 1. Executive Summary

The simulator currently generates arrivals as a **continuous-time Poisson process** by drawing exponential inter-arrival times with the inverse-CDF formula:

```
F(t) = 1 - e^(-λt)
t = -ln(U) / λ,    U ~ Uniform(0, 1)
```

This is already the continuous-time equivalent of the Poisson arrival model. It is mathematically correct for `λ` events per minute.

The alternative described by the teacher's/friend's **Poisson cumulative probability** formula is the **discrete-interval count method**:

```
P(X = x) = e^(-m) * m^x / x!
F(x) = sum(k = 0..x) e^(-m) * m^k / k!
```

where `m = λ × Δt` is the expected number of arrivals in one time interval `Δt`.

The two methods describe the same Poisson process when used correctly, but they differ in:

- what is sampled (inter-arrival **time** vs. arrival **count** in an interval),
- time resolution / placement of arrivals,
- random-number consumption,
- how the simulation loop schedules events,
- what inputs the user must provide (e.g., time-step length for the discrete method).

Crucially, the number **14–18** is most likely a misreading of the Poisson CDF approaching 1 at 9 decimal places. For `λ = 2.89`, `F(18) = 0.999999999695`, which rounds to `1.000000000` at 9 decimal places. That means counts above 18 are negligibly unlikely in a **single interval with mean 2.89**. It does **not** mean a 10,000-minute run should contain only 14–18 arrivals.

Expected arrivals over 10,000 minutes at `λ = 2.89/min` is:

```
λ × T = 2.89 × 10,000 = 28,900
```

Both generation methods should produce approximately that total when configured consistently. Changing the sampling method alone cannot reduce the total to 14–18 while keeping `λ = 2.89/min` and `T = 10,000 min`.

---

## 2. Mathematical Background

### 2.1 Method A — Continuous-time exponential inter-arrivals

This is the standard way to simulate a Poisson process event by event.

Given a rate `λ` (arrivals per unit time):

- The time between consecutive arrivals has an exponential distribution:
  - PDF: `f(t) = λ e^(-λt)`, `t ≥ 0`
  - CDF: `F(t) = 1 - e^(-λt)`
- Inverse-transform sampling:
  - Draw `U ~ Uniform(0,1)`
  - Solve `F(t) = U`:
    ```
    t = -ln(1 - U) / λ
    ```
    Because `1 - U` has the same uniform distribution as `U`, implementations usually use:
    ```
    t = -ln(U) / λ
    ```
- Inter-arrival times are independent.
- Arrival count in any interval of length `T` is Poisson with mean `λT`.
- Expected total count over `T`: `λT`.
- Variance of total count: `λT`.
- Time is continuous; arrivals are scheduled at exact event times.
- Each new arrival normally consumes one uniform random draw.

**Typical simulation loop:**

1. Place first arrival at `t = 0` (current convention) or draw a first gap.
2. While the feasible event queue is not empty:
   - Pop earliest event.
   - Process arrival/service.
   - After an arrival, draw the next gap `t_next = t_current + interarrival`.
   - Schedule the next arrival only if it is inside the arrival window.
3. Stop generating arrivals at the horizon/session close; allow in-progress services to drain.

**When appropriate:** Exact M/M/c or any continuous-time queue model, event-step trace, hand-walkable event logs, arrival times that matter for waiting-time and queue-length statistics.

---

### 2.2 Method B — Poisson count per discrete time interval

Instead of drawing individual inter-arrival times, divide simulated time into intervals of length `Δt` (for example, 1 minute). For each interval:

- Expected count is `m = λ × Δt`.
- Number of arrivals in that interval is a Poisson random variable `X`:
  ```
  P(X = x) = e^(-m) * m^x / x!,    x = 0, 1, 2, ...
  ```
- Cumulative distribution:
  ```
  F(x) = P(X ≤ x) = sum(k = 0..x) e^(-m) * m^k / k!
  ```
- Inverse-CDF sampling:
  - Draw `U ~ Uniform(0,1)`.
  - Choose the smallest integer `x` such that `F(x) ≥ U`.
  - Generate `x` arrivals for this interval.
- Repeat for every interval until the simulation horizon.

**Cumulative probability approaches 1:** `F(x) → 1` as `x → ∞` because the sum over all possible counts equals 1. This is a standard property of a probability distribution, not an arrival stopping rule. When computing a table, the tail becomes smaller than a chosen precision at some `x`. For `Poisson(2.89)`:

| `x` | `P(X ≤ x)` | To 9 decimal places |
|---:|---:|---:|
| 5 | 0.926763283 | 0.926763283 |
| 7 | 0.990302486 | 0.990302486 |
| 14 | 0.999999576 | 0.999999576 |
| 15 | 0.999999924 | 0.999999924 |
| 16 | 0.999999987 | 0.999999987 |
| 17 | 0.999999998 | 0.999999998 |
| 18 | 0.999999999695 | **1.000000000** |

Meaning:

- In a **single interval** with expected count `m = 2.89`, counts above 18 have probability about `3.0 × 10^-10`.
- The 9-decimal CDF cutoff is at `x = 18`.
- Counts above 7 already have total probability below 1%.
- The expected count is still `2.89`, typically 0–7 arrivals.
- It does **not** mean the run should generate 14–18 total arrivals. The probability of `X = 18` is about `1.7 × 10^-9`; the probability of `X ≥ 14` is about `2.2 × 10^-6`.

Over `T = 10,000` minutes with `ΔT` intervals:

```
E[total arrivals] = number_of_intervals × m
                  = (T / Δt) × (λ Δt)
                  = λT
```

So with `λ = 2.89/min`, `T = 10,000 min`, and `Δt = 1 min`:

- Number of minute intervals: 10,000
- Mean arrivals per minute: 2.89
- Expected total arrivals: 28,900
- Standard deviation of total: `sqrt(28,900) = 170`

The same expected count as Method A.

**Sampling precision note:** Computing Poisson terms and sums to 9 decimal places is fine for a display table, but sampling should use full double precision and a deterministic tail/exhaustion rule. The inverse CDF step should find the smallest `x` such that `F(x) ≥ U`; if `F` is rounded to 9 dp during sampling, the mapping is slightly distorted. Use a numerically stable recurrence:

```
p_0 = exp(-m)
p_x = p_(x-1) * m / x
F_x = F_(x-1) + p_x
```

For large `m`, direct factorial/power evaluation overflows or loses precision; a robust implementation should use recurrence/logarithms or a library Poisson sampler. For `Δt` = 1 min and `m ≈ 2.89`, the recurrence is simple and well-conditioned.

**When appropriate:** The course requires explicit Poisson cumulative-probability tables per interval, or a batch/count-based simulation where arrivals are grouped by minute/period. If exact event times matter (waiting times, service start order, queue-length trajectory), you must also define where inside each interval the `x` arrivals happen.

---

## 3. Comparison of the Two Methods

| Aspect | Method A — Exponential inter-arrivals | Method B — Poisson count per interval |
|---|---|---|
| What is sampled | Time gap between arrivals | Count of arrivals in a fixed interval |
| Distribution used directly | Exponential `Exp(λ)` | Poisson `Poisson(λΔt)` |
| Formula | `t = -ln(U)/λ` | `x = min{x : Σ e^-m m^k/k! ≥ U}`, `m = λΔt` |
| Time model | Continuous event times | Discrete intervals of width `Δt` |
| RNG draws | One uniform per inter-arrival gap | One uniform per interval (plus extra if random placement inside interval) |
| Expected total over `T` | `λT` | `λT` |
| Variance of total | `λT` | `λT` |
| Same underlying process? | Yes — Poisson process | Yes, if interval counts are Poisson and arrival positions are handled as a continuous-time process / uniformly within intervals |
| Arrival times | Exact real times | Needs a placement rule: interval start, end, or uniform/random inside interval |
| Queue metrics accuracy | Exact for continuous-time M/M/c | Depends on placement rule; batching at boundaries distorts waits/queue lengths |
| Natural for hand calculation | Event-by-event, 1 RNG draw per gap | Table/interval-by-interval, directly matches cumulative Poisson tables |
| Suits calendar sessions | Easily: stop scheduling at window end, gate by calendar | Must define intervals across open windows and closed gaps; skip/ignore closed-period intervals |
| Main additional input | None beyond `λ` and horizon | Interval width `Δt`; placement rule for arrivals inside each interval |
| Existing code support | Already implemented | Not implemented (needs a new sampler and scheduling path) |

**Equivalence caveat:** Method B is only equivalent to Method A for queueing metrics if arrivals within an interval are not all forced to the interval boundary and if the interval is small enough or placement is handled correctly. A common exact construction is:

1. For interval `[t, t + Δt)`, draw count `X ~ Poisson(λΔt)`.
2. If `X > 0`, draw `X` independent uniform positions inside the interval, sort them, and schedule arrival events at those times.

That produces a true Poisson process (superposition property), at the cost of extra random draws for positions. If instead all `X` arrivals are placed at the interval start/end, the process is a discrete-time batch approximation and changes waiting times and queue lengths.

---

## 4. Current Implementation in This Repository

No changes have been made yet. The current arrival path is:

### 4.1 Input and unit conversion

- `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs`
  - Holds manual `λ` (`ManualLambda`), manual stage `μ` values, `ParameterMode` (`RateWise` / `MeanWise`), and `TimeUnit` (`Minutes`, `Seconds`, `Hours`, `Days`, `Sessions`).
  - In `TryBuildRunParameters()`:
    - Rate-wise values convert to per-minute by `ToPerMinute(value, TimeUnit)`.
    - Mean-wise values are inverted first (`1 / value`) and then converted.
    - `TimeUnit.Minutes` has factor `1`, so entering `2.89` rate-wise in minutes yields `ManualArrivalRate = 2.89` per minute.
  - Diagnostic horizon comes from `ResolveDiagnosticMinutes()`:
    - `1 hour` → 60 min
    - `15 minutes` → 15 min
    - `Custom minutes…` → parsed `CustomMinutes` field (default text `"10000"`), must be ≥ 1.
  - `SimulationParameters` carries `RunMode`, `HorizonMinutes`, manual λ, manual μ list, seed, etc.

### 4.2 Coordinator and topology creation

- `src/OpdSimulator.App/Services/SimulationCoordinator.cs`
  - `Run(SimulationParameters, DataBindingResult?, Action<string>?)` resolves arrival rate:
    - manual λ wins if provided;
    - otherwise fitted/window λ.
  - Builds `NetworkTopology` with that arrival rate and stage specs.
  - For Diagnostic trace, calls:
    ```csharp
    engine.Run(topology, parameters.Seed, parameters.HorizonMinutes, sink)
    ```
  - For calendar modes, calls:
    ```csharp
    engine.Run(topology, calendar, parameters.GeneratorDays, parameters.Seed, sink)
    ```
  - Default arrival distribution is Exponential. For non-exponential families, a `DistributionSpec` is passed and relocated with `DistributionSpecOperations.WithMean` to the resolved λ.
  - Stability check (`topology.Validate()`) refuses any stage with `ρ = λ_stage / (c × μ) ≥ 1` as `UnstableSystemException`.
  - With `λ = 2.89/min`, `μ = 0.7/min`, and `c = 1`, `ρ = 4.13 ≥ 1`, so the current code should refuse the run before generating patients. If a run with those numbers appeared to complete and show ~20,000 patients, the actual entered values, time unit, server count, or mode must have differed.

### 4.3 Engine arrival loop

- `src/OpdSimulator.Core/Engine/Engine.cs`, `RunCore(...)`
  - `topology.Validate()` is called first.
  - RNG is seeded via `_random.SetSeed(seed)` before any draws.
  - Default arrival path (`topology.ArrivalDistribution == null`):
    - `_legacyInterarrivalSampler = new ExponentialSampler(_random)`
  - First event is always scheduled at `t = 0`:
    ```csharp
    fel.Enqueue(new Event(0, EventType.Arrival, nextPatientId));
    ```
    This is a deterministic first arrival at the start of the run (CONTEXT §4.3 convention), not an exponential draw.
  - For every arrival in `HandleArrival(...)`:
    - `inWindow` / calendar admission is evaluated (diagnostic mode has no calendar, so all arrivals are admitted).
    - The next gap is sampled:
      ```csharp
      interArrival = _legacyInterarrivalSampler.Sample(arrivalRate)
      ```
      which is:
      ```csharp
      double u = _random.NextDouble();
      if (u <= 0) u = double.Epsilon;
      return -Math.Log(u) / rate;
      ```
    - `nextArrivalTime = clock + interArrival`.
    - The next arrival is scheduled only if `nextArrivalTime < stopTime`:
      - Diagnostic trace: `stopTime = horizonMinutes` (strict `<`, so arrivals at exactly `T` are excluded).
      - Calendar modes: `stopTime` is the close of the last operating session's arrival window; arrivals outside windows are gated out but the continuous stream continues (calendar gate).
    - Each scheduled gap is stored in `GeneratedInterArrivalSamples`.
    - `nextPatientId` increments; an `Arrival` event is pushed to the FEL.
  - Services in progress after the arrival window drain to completion: arrivals stop, but FEL service events still run until empty.
  - The number of admitted arrivals, per-stage metrics, trace rows, RNG draw rows, and generated samples are recorded.
  - Non-exponential arrival options (Gamma, Normal, Lognormal, Uniform, Deterministic) use `DistributionSamplerFactory` and `NextPositiveArrival(...)`; Exponential keeps the legacy sampler so existing seed-42 regression values remain unchanged.

### 4.4 Why the current engine gave thousands of arrivals

For Diagnostic trace with `λ = 2.89/min` and `HorizonMinutes = 10,000`:

- Arrivals are scheduled continuously from `t = 0` while `t < 10,000`.
- Expected inter-arrival gap = `1 / 2.89 ≈ 0.346 min` (~20.8 seconds).
- Expected arrivals ≈ `1 + 2.89 × 10,000 = 28,901` including the deterministic arrival at `t = 0` (exactly `29,000` scale; boundary convention adds one).
- The count `~20,000–29,000` is consistent with `2.89/min`, not a broken inverse-CDF implementation.
- `μ = 0.7/min` would make this M/M/1 unstable (`ρ ≈ 4.13`), so the run should have been refused unless `c`, values, or units were different.

### 4.5 Where the 14–18 number likely came from

As shown in §2.2, `Poisson(2.89)` has `F(18) ≈ 0.999999999695`, which rounds to `1.000000000` at 9 decimal places. The range 14–18 covers the last rows before the CDF hits full 9-decimal display precision:

- `F(14) ≈ 0.999999576`
- `F(15) ≈ 0.999999924`
- `F(16) ≈ 0.999999987`
- `F(17) ≈ 0.999999998`
- `F(18) ≈ 1.000000000` to 9 dp

This is a property of the **upper tail per single interval**, not a count for the 10,000-minute horizon. The expected count in one minute is 2.89; the expected count over 10,000 minutes is 28,900.

If the assignment actually meant `λ = 2.89` is the expected **total** count for the whole run (not per minute), then the corresponding per-minute rate is `2.89 / 10,000 = 0.000289/min`. Then expected total is 2.89 (typical counts 0–7; 18 is the far 9-dp upper cutoff). Neither Method A nor Method B will deterministically produce 14–18 total arrivals in that case; they sample around 2.89.

---

## 5. Requirements for Method A (Current Exponential Approach)

If the desired implementation is to keep continuous-time exponential inter-arrival generation:

### Required inputs
- `λ` in events per time unit, plus the chosen time unit; or mean inter-arrival time in mean-wise mode.
- Run horizon (Diagnostic trace minutes) or calendar operating sessions.
- Seed.
- Server counts and service rates/distributions.
- Stability requirement: for every stage, `ρ_i = λ_i / (c_i × μ_i) < 1`.

### Required behavior
1. **Unit normalization:** convert λ to per-minute before passing to the engine (current `ToPerMinute` handles Minutes/Seconds/Hours/Days/Sessions).
2. **Validation:** refuse `λ ≤ 0`, unstable `ρ ≥ 1`, invalid horizon (`≤ 0`), and (for calendar) invalid day/session count.
3. **RNG and reproducibility:** a seeded random source; one uniform draw per inter-arrival; deterministic same seed → same arrival stream. Must account for any future change to RNG consumption in golden regression tests.
4. **First-arrival convention:** current code schedules first arrival at `t = 0`; if switching to exponential first gap from `t = 0`, the total count convention and tests must be updated.
5. **Boundary rule:** arrivals are scheduled only when the next arrival time is strictly before the stop time (`< horizonMinutes`, `< session window close`). Document and test `==` boundary behavior.
6. **Calendar gating:** in clinic-day/multi-day modes, the Poisson stream continues across closed periods but arrivals outside open-day windows are rejected (`NotAdmittedArrivals`) and not served; stops at the last session's arrival window close; services drain afterward.
7. **Per-stage service routing:** arrival service draws must use the configured per-stage distribution; leaving service times unchanged when only arrivals change.
8. **Logging/trace:** log each arrival/inter-arrival draw at the configured trace level; keep event ordering deterministic (arrival vs completion ties: see engine's tie rule).
9. **Statistics:** count admitted arrivals, queue/wait metrics, utilisation, per-session counts, generated inter-arrival samples; maintain existing result contracts.
10. **Tests:** known M/M/1 analytical comparison; same-seed reproducibility; horizon boundary; calendar windows; unstable refusal; existing golden regression (currently seed 42 → served 29,892, wait 0.724 for its fixture) only changes if the arrival RNG stream changes.

### Optional precision/rounding requirement (if teacher explicitly requires 9 decimal places)
- Decide **what** is rounded to 9 dp: `U`, the CDF `F(t)`, or the inter-arrival `t`.
- Implement in the exponential sampler(s) or in a dedicated arrival RNG wrapper so service-time sampling is not accidentally affected.
- Rounding `U` to 9 dp changes RNG stream/golden tests and is statistically negligible for `λ = 2.89/min`; it does **not** produce 14–18 total arrivals.
- If the teacher instead requires a fixed random-number table, implement a deterministic table-backed `IRandomSource` and define what happens when the table is exhausted.

### What changes are required now?
- **If the goal is mathematically correct M/M/1 arrival simulation and λ truly means 2.89/min over 10,000 min:** no algorithmic change is required. The current Method A logic already implements the inverse-CDF exponential/Poisson process. Confirm the unit/assignment mismatch and the 14–18 interpretation with the teacher.
- **If the course requires Poisson CDF table generation, or `Δt` batching:** implement Method B (below). Do not replace a correct continuous process with a discrete approximation unless the course requirement and metrics allow it.

---

## 6. Requirements for Method B (Poisson Count per Time Interval)

If the desired implementation is to generate a **Poisson-distributed number of arrivals per interval** via the cumulative probability table:

### Required design decisions (must be specified before coding)
1. **Interval length `Δt`:** fixed 1 minute? configurable per run? session-aware? (The assignment says 10,000 minutes; a `Δt = 1 minute` step means 10,000 steps.)
2. **Time-step boundary convention:** intervals `[0, Δt), [Δt, 2Δt), …`; exactly which interval owns `t = T`; whether arrival at interval start belongs to that interval.
3. **Arrival placement within interval:** 
   - all at interval start,
   - all at interval end,
   - evenly spaced, or
   - `X` independent uniform positions inside the interval (exact Poisson process equivalent).
   Placement affects waits/service ordering; must be explicitly chosen and tested.
4. **Interval counts vs. events:** is the simulation loop still event-driven with individual `Arrival` events, or does it process batch counts per step? Event-driven individual arrivals preserve service/routing/trace behavior; batch-only processing changes metrics semantics.
5. **Exact sampling vs. precomputed CDF table:** use recurrence/inverse CDF with full precision and a tail fallback; 9-dp rounding only for display if requested.
6. **Seed/RNG consumption:** one uniform per interval; additional uniforms for arrival positions/tie-breaking if chosen. Document draw order and update deterministic regression expectations.
7. **Calendar interaction:** how intervals map to open 165-minute windows and overnight/closed days; whether closed periods are skipped or generated and gated; how `NotAdmittedArrivals` behaves.
8. **Large-horizon performance:** 10,000 steps is small; if `Δt` is very small or horizon huge, precompute/inverse-CDF efficiently; avoid factorial overflow for large `m`.

### Required behavior
1. For each interval/step, compute `m = λ × Δt` (λ normalized to per-minute first; if `TimeUnit` is not minutes, convert consistently). In a calendar run, only generate for active arrival windows unless the model explicitly requires otherwise.
2. Draw `U ~ Uniform(0,1)` and sample `X` with `Poisson(m)`:
   ```
   p = exp(-m)
   cdf = p
   x = 0
   while cdf < U:
       x += 1
       p *= m / x
       cdf += p
   return x
   ```
   Need guard for `U == 0`, floating rounding at `cdf ≈ 1`, and a maximum iteration safety bound; optionally use MathNet/MathNet.Numerics `Poisson` or a normal approximation for very large mean if allowed.
3. Generate `X` arrival events in the interval according to the chosen placement rule:
   - if random placement: draw `X` offsets while `X > 0`; sort offsets; create arrival events at `stepStart + offset`; ensure offsets `< Δt` and handle duplicate timestamps by deterministic patient ID/order;
   - if fixed placement: create events at step start/end; document approximation.
4. Gate/enforce horizon and arrival windows:
   - Diagnostic trace: generate steps covering `[0, horizon)`; discard arrivals outside horizon if placement is end-bounded; no calendar gate.
   - Clinic/multi-day: generate only inside each open session's arrival window or rely on existing `CalendarGate` and record `NotAdmittedArrivals`; stop at final session close; drain services after close.
5. Preserve event queue ordering, server/routing behavior, per-stage service samplers, trace levels, metrics, token display, and results contracts.
6. Continue to validate stability (`ρ < 1`) before drawing RNG.
7. Emit trace/log records for each step's count (at debug/verbose) and each arrival event as before; generated arrival sample buffers:
   - `GeneratedInterArrivalSamples` can be reconstructed from actual sorted arrival times (difference between consecutive arrival times, with first gap convention documented), or add a count-series accessor if needed by UI/tests.
8. Preserve same-seed reproducibility and write new tests.

### Required code changes (map)
- **Core — new sampler:** `src/OpdSimulator.Core/Distributions/PoissonSampler.cs` (or equivalent) implementing Poisson `P(X=x)` CDF/inverse sampling with recurrence, validation, and tests. Add unit tests for mean/variance, CDF cutoff behavior, `m=2.89`, `m` small/large, boundary `U`.
- **Core — arrival configuration:** extend `NetworkTopology` (or `SimulationParameters` / arrival process spec) to represent `PoissonInterval` with `Δt` and placement rule; validate `λ`, `Δt`, and horizon.
- **Core — Engine:** in `RunCore`/`HandleArrival` add an arrival-generation strategy branch. Either:
  - pre-generate/schedule all interval counts and their arrival events step-by-step (preferred for deterministic ordering), or
  - at step boundaries sample next `X` and schedule `X` arrivals.
  Current `HandleArrival` schedules the next arrival one gap at a time from exponential sampler; needs restructuring for batch-per-step schedules. Preserve tie ordering and calendar gating.
- **App — UI/config:** if interval width/placement are user-selectable, add fields in `ConfigPanelViewModel`/`ConfigPanel.axaml` and persist/preset mapping; if fixed by assignment, document fixed 1-minute behavior instead of adding UI. Ensure unit conversion and validation.
- **App — Coordinator:** pass the arrival method/Δt/placement into `NetworkTopology`; keep existing λ resolution and stability refusal.
- **CLI:** add/align flags if the CLI must support the new method; otherwise keep CLI exponential and document limitation.
- **Tests:** update/add Core tests (Poisson sampler, engine per-step counts, boundary/calendar, reproducibility, expected total scaling); App tests (config validation, coordinator wiring, widget/results consistency); any golden regression tests whose RNG stream changes (current D-054 seed-42 served 29,892 / wait 0.724 will change if default arrival path is replaced).
- **Docs:** update `docs/USER_MANUAL.md`, `docs/DEV_LAUNCH.md`, `docs/DECISIONS.md`, `docs/CONTEXT.md`, `docs/REQUIREMENTS.md` once the method/UX is agreed (deferred per current instruction).

### Required tests (minimum)
- Poisson sampler statistical checks: sample mean/variance ≈ `m`; `P(X=x)` matches recurrence; `m = 2.0, 2.89, 10, 100`; rejection/guard boundaries.
- Fixed seed/step sequence reproducible.
- Count sum over 10,000 one-minute steps with `λ = 2.89` is ~28,900 within statistical tolerance (not 14–18).
- Single-interval CDF for `m = 2.89`: `F(17)` not rounded to 1 at 9 dp; `F(18)` does; count 18 probability negligible.
- Arrival positions within interval sorted, within bounds; no arrival at/after horizon; arrivals at interval boundaries deterministic.
- Calendar: counts only inside open window or gating preserved; closed days skipped; per-session arrays consistent.
- Queue metrics against analytical M/M/1 for stable parameters; compare Method A vs B with uniform placement.
- Stability refusal still occurs for unstable configs.

---

## 7. Achieving the Desired Outcome by Different Methods

The "desired outcome" needs to be defined precisely because there are two incompatible readings:

### Reading 1 — Requirement is a correct M/M/1 simulation for 10,000 minutes with `λ = 2.89/min`
- **Method A (current):** already meets this mathematically: expected arrivals `≈ 28,900`, continuous-time events, exact M/M/1 routing. No calculation-logic change needed. If the teacher insists the count should be 14–18, the disagreement is about λ units/horizon/interpretation of the Poisson table, not the exponential sampler.
- **Method B (Poisson per minute):** also produces expectation `≈ 28,900` over 10,000 minutes, with arrival times resolved to 1-minute placement resolution (unless uniform positions are used). Only implement if the course requires the cumulative-Poisson procedure. It does not satisfy a requirement of "14–18 total arrivals" either.

### Reading 2 — Requirement is to reproduce the teacher's Poisson cumulative-probability procedure
- **Method B** is the direct match: compute `m = λΔt` (likely 2.89 for `Δt = 1 minute`), sample `X` per minute via `Poisson(m)` inverse CDF, schedule `X` arrivals, repeat 10,000 times. Total will still be ~28,900; the cumulative table saturates at `x = 18` for 9-dp display precision in one minute, not for the run.
- **Method A** cannot be made to "use the Poisson cumulative table" directly; it uses the exponential inverse CDF, which is the continuous-time equivalent. One could derive exponential gaps from adjacent Poisson event times only by first generating counts; that is essentially Method B.

### Reading 3 — Teacher expects 14–18 **total** arrivals over 10,000 minutes
- Neither method can produce that from `λ = 2.89/min` and `T = 10,000 min` without changing the model inputs/horizon/units.
- Possible corrections:
  1. λ was intended as **total expected arrivals over the run**: `λ_total = 2.89` → rate = `2.89 / 10,000 = 0.000289/min` (or horizon smaller). Then counts are around 0–7 typically; 14–18 is only the 9-dp far-tail cutoff, not a typical sample.
  2. λ was in a larger time unit accidentally: e.g., `2.89` per **day** gives `2.89 × (10,000 / 1440) ≈ 20.1` expected total over 10,000 minutes — the only common unit interpretation near 14–18. If that was intended, enter time unit **Days** (and check μ's units/stability).
  3. Horizon intended was about **5–6 minutes** (not 10,000), or the teacher computed counts for one short interval.
- Regardless of method, simulation is stochastic: you cannot guarantee exactly 14–18; expected count must be derived from `λ × T`.

### Recommended next decision
Before coding:
1. Obtain the exact assignment/teacher calculation and confirm whether 18 was the Poisson CDF 9-dp cutoff or a claim about total arrivals.
2. Confirm exact λ, μ and their units, server count, and horizon.
3. Decide whether the course requires **Method B specifically** (Poisson counts per interval) or whether **Method A** is acceptable as the continuous-time equivalent.
4. If Method B is required, choose `Δt` and within-interval arrival placement; then implement the file map in §6 and validate that expected total remains `λT`, explaining why 14–18 is not the total.

---

## 8. Bottom Line

- The current simulator already uses the cumulative distribution of the exponential inter-arrival time via its inverse (`t = -ln(U)/λ`), which is the standard event-driven realization of a Poisson process with rate `λ`.
- The teacher's formula is the Poisson **count** PMF `e^(-m) m^x/x!`; summed over `x` it reaches 1 because it is a complete probability distribution. For `m = 2.89`, the 9-dp cumulative table reaches `1.000000000` at `x = 18`. That is not the total number of arrivals over 10,000 minutes.
- With `λ = 2.89/min`, the expected total over 10,000 minutes is `28,900` under either correct method. A 14–18 total would require a different λ/horizon/unit interpretation.
- Implementing Method B requires choosing an interval length, placement rule, Poisson inverse-CDF sampler, engine scheduling changes, calendar integration, tests, and documentation; the current code has none of that. Method A needs no algorithmic change unless the teacher specifically requires 9-decimal rounding/fixed random table convention.
