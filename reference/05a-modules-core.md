# Section 6a — Module Reference: `OpdSimulator.Core`

`OpdSimulator.Core` has **45 tracked `.cs` files** and 4,956 lines. It has no
UI dependency and no project reference at all: its only packages are
MathNet.Numerics and Serilog (§3). Every engine, distribution, calendar and
trace type the rest of the system uses is defined here.

Every file in the project appears in this section. Files are grouped by folder
in the order the solution builds them conceptually: primitives → distributions
→ calendar → network → engine → trace.

---

## 6a.1 `Analytics/` — closed-form reference models

### `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs` (250 lines)

| Type | Line | Role |
|---|---|---|
| `AnalyticalModelFamily` (enum) | `:8` | Selects the closed-form model |
| `AnalyticalModelInputs` (record) | `:29` | λ, μ, c, and shape inputs for one stage |
| `AnalyticalModelResult` (record) | `:49` | Predicted Wq, W, Lq, L, ρ, P(wait) |
| `AnalyticalModels` (static) | `:81` | The formulas themselves |

This is the analytical side of the validation deliverable: the GUI's
"Analytical validation" widget and the CLI's `validate` verb both compare a
simulated run against the numbers produced here. `AnalyticalModels` exposes
the M/M/c, M/G/c and M/D/c families named by the enum; the result record
carries both the per-stage prediction and the steady-state precondition, which
is why `MinimumSteadyStateMinutes` lives in the App's comparison service
rather than in the formula (`src/OpdSimulator.App/Services/AnalyticalValidationService.cs:81`).

---

## 6a.2 `Calendar/` — the OPD week

### `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs` (193 lines)

Defines the operating week and the arrival window. The defaults are fixed as
constants rather than configuration:

- `MinutesPerDay = 1440` (`:32`)
- `DefaultWindowStartMinutes = 8*60+15` = 08:15 (`:35`)
- `DefaultWindowEndMinutes = 11*60` = 11:00 (`:38`)
- `DefaultOpenDays` = the clinic's open weekdays (`:41`)

`OpenDurationMinutes` is the window length (`:92`), `DayOfWeekAt(int)` maps a
run-day index to a weekday (`:100`), `EnumerateSessions(int)` materialises the
nth-open-day sequence (`:130`), `IsInArrivalWindow(double)` gates arrivals
(`:163`), and `FormatClock(double)` renders simulation minutes as a clock time
for the trace (`:182`).

### `src/OpdSimulator.Core/Calendar/ClinicSession.cs` (31 lines)

`ClinicSession` (`:31`) is one operating session: its session index, calendar
day, opening and closing minute. It is the unit the engine's per-session
result arrays (`AdmittedPerSession`, `BacklogPerSession`, `DrainPerSession`)
are indexed by (`src/OpdSimulator.Core/Engine/SimulationResult.cs:84-123`).

---

## 6a.3 `Distributions/` — sampling and specs

### The contracts

| File | Type | Line | Contract |
|---|---|---|---|
| `src/OpdSimulator.Core/Distributions/IDistributionSampler.cs` | `IDistributionSampler` | `:17` | Draw a sample; evaluate density and CDF |
| `src/OpdSimulator.Core/Distributions/IRandomSource.cs` | `IRandomSource` | `:11` | The one seam every sampler draws through |
| `src/OpdSimulator.Core/Distributions/DistributionSpec.cs` | `DistributionSpec` (record) | `:13` | Declarative family + parameters |
| `src/OpdSimulator.Core/Distributions/DistributionFamily.cs` | `DistributionFamily` (enum) | `:6` | Six families, numbers fixed by contract |

`DistributionFamily` documents its enum order as part of the public contract —
existing values must keep their numbers and new families are appended
(`src/OpdSimulator.Core/Distributions/DistributionFamily.cs:3-5`). The members
are Exponential=0, Deterministic=1, Normal=2, Lognormal=3, Gamma=4, Uniform=5
(`:9-23`).

`DistributionSpec` is deliberately permissive: not every family uses every
field, and the factory reads only the fields its family needs
(`src/OpdSimulator.Core/Distributions/DistributionSpec.cs:13-20`).

### The implementations

| File | Type | Line | Backing |
|---|---|---|---|
| `src/OpdSimulator.Core/Distributions/ExponentialSampler.cs` | `ExponentialSampler` | `:11` | Inverse-CDF, parameterised by mean |
| `src/OpdSimulator.Core/Distributions/ExponentialDistributionSampler.cs` | `ExponentialDistributionSampler` | `:12` | Inverse-CDF, spec-facing |
| `src/OpdSimulator.Core/Distributions/DeterministicSampler.cs` | `DeterministicSampler` | `:19` | Returns the mean on every draw |
| `src/OpdSimulator.Core/Distributions/NormalSampler.cs` | `NormalSampler` | `:4` | MathNet.Numerics |
| `src/OpdSimulator.Core/Distributions/LognormalSampler.cs` | `LognormalSampler` | `:21` | MathNet.Numerics, units of X |
| `src/OpdSimulator.Core/Distributions/GammaSampler.cs` | `GammaSampler` | `:18` | MathNet.Numerics, shape/scale |
| `src/OpdSimulator.Core/Distributions/UniformSampler.cs` | `UniformSampler` | `:4` | MathNet.Numerics |

Two exponential samplers exist because the engine was built around
`ExponentialSampler` before the spec-driven `IDistributionSampler` abstraction
arrived; both use the same inverse-CDF transform. This is duplication, not a
layering: `ExponentialDistributionSampler` is the one
`DistributionSamplerFactory` constructs.

### `src/OpdSimulator.Core/Distributions/DistributionSamplerFactory.cs` (116 lines)

`DistributionSamplerFactory` (`:10`) is the only place a `DistributionSpec`
becomes a sampler. Validation is centralised here so a bad spec is rejected
before any sampler exists and every failure names the offending field
(`:4-8`, `:24`). This is why callers can construct specs freely and only learn of
invalid combinations at the factory boundary.

### `src/OpdSimulator.Core/Distributions/DistributionSpecOperations.cs` (229 lines)

`DistributionSpecOperations` (`:25`) holds the two operations that need more
than a record copy:

1. rescaling the location without changing the shape — used when the UI
   changes the time unit (minutes ↔ hours ↔ days) without refitting; and
2. deriving the squared coefficient of variation that the analytical models
   consume (`src/OpdSimulator.Core/Analytics/AnalyticalModels.cs`).

Keeping these here means the time-unit logic has one implementation and the
samplers stay unit-agnostic.

### `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs` and `src/OpdSimulator.Core/Distributions/MathNetRandomAdapter.cs`

`SeededRandomSource` (`:12`) is the production `IRandomSource`: a
`System.Random` with an explicit seed, so a run with seed 42 is reproducible.

`MathNetRandomAdapter` (`:32`) adapts that `IRandomSource` to MathNet's
`RandomSource` base class, because MathNet's distribution constructors demand
one. The adapter is the only place the two random-number worlds meet; it
exists so MathNet-backed samplers draw from the same deterministic stream as
the inverse-CDF samplers.

---

## 6a.4 `Events/` — the event model

### `src/OpdSimulator.Core/Events/EventType.cs` (27 lines)

Four members, and the underlying values are load-bearing
(`src/OpdSimulator.Core/Events/EventType.cs:6-11`):

| Member | Value | Meaning |
|---|---|---|
| `Arrival` | 0 | New patient at stage 0 |
| `ReceptionEnd` | 1 | Stage 0 service completion |
| `ScreeningEnd` | 2 | Stage 1 service completion |
| `DoctorEnd` | 3 | Stage 2 service completion |

The enum value defines the deterministic tie-break order when two events share
a clock time (arrival before completions, earlier stages before later), and
`stageIndex → completion event` is the mapping that keeps the engine
stage-generic (`:6-11`).

### `src/OpdSimulator.Core/Events/Event.cs` (62 lines)

`Event` (`:15`) is a scheduled future event: clock time, type, patient and
stage. It implements `IComparable<Event>`; the comparison is (time, type
value, sequence) so equal-time events are ordered deterministically rather
than by heap accident. Determinism is a testability requirement, not a
nicety: the trace and the reproducible-seed tests both depend on it.

### `src/OpdSimulator.Core/Events/FEL.cs` (51 lines)

`FEL` (`:14`) is the future event list — the ordered set of pending events,
built on a priority queue. The engine only ever `Schedule`s and `Next`s; it
never sorts the whole set, which keeps the loop O(log n) per event.

---

## 6a.5 `Patients/`, `Queues/`, `Servers/`

### `src/OpdSimulator.Core/Patients/Patient.cs` (104 lines)

`Patient` (`:15`) carries identity, arrival time, per-stage timestamps and the
stage it is currently waiting for or being served at. The stage timestamps are
what every wait-time metric is computed from after the run; the patient does
not know the network, only where it has been.

### `src/OpdSimulator.Core/Queues/Queue.cs` (51 lines)

`Queue` (`:14`) is the single FIFO per stage. It is deliberately not
`System.Collections.Generic.Queue<T>`: the engine needs a stable count and a
deterministic dequeue order, and the wrapper documents that contract at the
type.

### `src/OpdSimulator.Core/Servers/Server.cs` (84 lines)

`Server` (`:13`) is one service station — one receptionist, screening table or
doctor. It holds the busy flag and, when busy, the patient being served. A
stage owns `c` of these.

### `src/OpdSimulator.Core/Servers/IServerSelectionPolicy.cs`, `src/OpdSimulator.Core/Servers/LowestIdSelection.cs`, `src/OpdSimulator.Core/Servers/RandomIdleSelection.cs`

When several servers are idle, someone must choose. `IServerSelectionPolicy`
(`:19`) is that decision. `LowestIdSelection` (`:17`) reproduces the
Milestone-1 lowest-index behaviour, documented in its own summary as a latent
bug (D-017); `RandomIdleSelection` (`:17`) is the production policy and picks
uniformly among idle servers. `RandomIdleSelection` draws from `IRandomSource`,
so server assignment is reproducible under a fixed seed.

---

## 6a.6 `Stages/` — network configuration and run-time state

### `src/OpdSimulator.Core/Stages/StageSpec.cs` (118 lines)

`StageSpec` (`:23`) is the immutable description of a stage: name
(`:86`), server count (`:89`), service rate (`:100`) and an optional
`DistributionSpec` (`:106`). `EffectiveServiceDistribution` (`:113`) supplies
an exponential spec when none was configured, which is how every older
code path keeps working unchanged.

The constructor (`:36`) validates the invariants — non-empty name, `c ≥ 1`,
`μ > 0` — so an invalid spec cannot reach the engine.

### `src/OpdSimulator.Core/Stages/Stage.cs` (68 lines)

`Stage` (`:24`) is the run-time counterpart: the spec plus the mutable FIFO
queue and the parallel `Server` instances the engine drives. Configuration and
run state are separate types on purpose; a `StageSpec` can be reused across
runs without carrying a queue from the previous one.

### `src/OpdSimulator.Core/Stages/NetworkTopology.cs` (485 lines)

The most consequential file in the project after `src/OpdSimulator.Core/Engine/Engine.cs`. It owns:

| Member | Line | What it decides |
|---|---|---|
| `EffectiveArrivalRate` | `:309` | Actual λᵢ reaching a stage, as probability mass over every route |
| `OfferedArrivalRate` | `:323` | Inflow before the admission cap |
| `RhoFor` | `:422` | ρᵢ = λᵢ / (cᵢ μᵢ) |
| `CreateStage` | `:437` | Materialise the run-time `Stage` |
| `Validate` | `:448` | Reject inconsistent topology |
| `CreateSingleStage` | `:475` | The M/M/c special case |

The comment at `:286-305` explains why the old product formula
λ₀ × Π(1 − p_exit) was replaced: a product over a single exit stage cannot
express bypass, because a bypassed patient reaches a downstream stage without
passing through the stages in between. The code therefore propagates
probability mass stage by stage and sums every route into a stage. Any
document or diagram that still shows the product formula is describing the
pre-D-179 behaviour.

`ScreeningArrivalCap` and `ScreeningCapStageIndex` (`:260`, `:267`) implement
the optional admitted-load cap; the engine refuses nothing when the cap is
unset (`ScreeningCapStageIndex == -1`).

---

## 6a.7 `Engine/` — the simulation loop

### `src/OpdSimulator.Core/Engine/Engine.cs` (1,301 lines)

The discrete-event core. Its public surface is three `Run` overloads
(`:143`, `:175`, `:227`); all three converge on `RunCore` (`:244`). The hot
path is:

| Step | Line | Behaviour |
|---|---|---|
| `HandleArrival` | `:622` | Admit or reject at the door; enqueue at stage 0 |
| `StartService` | `:721` | Pop FIFO, pick an idle server, schedule the completion |
| `HandleServiceEnd` | `:761` | Free the server, record service, route forward |
| `RouteTo` | `:899` | Apply exit / bypass / next-stage probabilities |
| `CalendarGate` (nested) | `:1018` | Decide whether the clock is inside an open session |

Two design facts are visible only in the code:

1. **Service sampling is per stage and family-aware.** `RunCore` builds one
   `IDistributionSampler` per stage from that stage's
   `EffectiveServiceDistribution` (`src/OpdSimulator.Core/Engine/Engine.cs:304-306`),
   so M/D/c, M/M/c and mixed networks run through one event loop. A stage with
   no explicit spec resolves to Exponential with mean 1/μ, and the legacy
   exponential path is kept bit-identical so the seed-42 regression still
   holds (`:300-303`).
2. **The clock is calendar-aware.** Arrivals outside the window are not
   admitted, and a run can span multiple sessions; the engine returns
   per-session arrays rather than collapsing them.

Note the stale doc comment on `MainViewModel.ApplyVerification`
(`src/OpdSimulator.App/ViewModels/MainViewModel.cs:463-466`) which still says
"the engine samples every stage exponentially regardless of the configured
family". The code immediately below it (`:479-485`) applies **per-stage**
specs, and Core builds per-stage samplers. The comment is drift inside the
source, not a description of current behaviour.

`CalendarGate` is nested because it needs the engine's calendar and clock but
is not part of the public surface.

### `src/OpdSimulator.Core/Engine/EngineConfig.cs` (90 lines)

`EngineConfig` (`:14`) is the immutable single-stage configuration: λ
(`:46`), μ (`:49`), `c` (`:52`), horizon (`:55`), seed (`:58`), stage name
(`:61`), optional trace sink (`:64`). `Rho` is a derived property, not a
stored one (`:69`), so it cannot drift from its inputs.

### `src/OpdSimulator.Core/Engine/SimulationResult.cs` (190 lines)

Three types in one file:

- `QueueSample` (`:12`) — one point of the queue-length-over-time series;
- `WaitSample` (`:35`) — one patient's wait, for the histogram;
- `SimulationResult` (`:46`) — the run report.

`SimulationResult` is an `init`-only record. Its fields are the contract every
consumer reads: totals (`:49-76`), per-server utilisation (`:64`),
per-session arrays (`:84-123`), generator days (`:137`) and the session list
(`:149`). The queue samples are taken once per processed event so the line
chart and the time-weighted average use the same evidence
(`:12-20`).

### `src/OpdSimulator.Core/Engine/StageMetrics.cs` (145 lines)

`StageMetrics` (`:14`) is the per-stage slice of the report: λᵢ, μᵢ, cᵢ, ρᵢ,
wait, queue length, utilisation and throughput. It exists so the results
panel can render a table without recomputing anything from the raw samples.

### `src/OpdSimulator.Core/Engine/StabilityVerdict.cs` (124 lines)

`StabilityBand` (`:7`) and `StabilityClassifier` (`:58`). The classifier maps
ρ to a band — stable, approaching saturation, saturated — and the band, not a
hard-coded threshold at the call site, drives the UI's colour and caption.
Defining the bands in Core means the CLI and the GUI cannot disagree about
what "unstable" means.

### `src/OpdSimulator.Core/Engine/UnstableSystemException.cs` (104 lines)

`UnstableStage` (`:14`) and `UnstableSystemException` (`:40`). The exception
carries a list of offending stages, each with its λᵢ, cᵢ, μᵢ and ρᵢ. It is
thrown only when the caller asks the engine to refuse an unstable topology;
the GUI's gate prevents that path and the coordinator turns it into a clean
message (`src/OpdSimulator.App/Services/SimulationCoordinator.cs:91`).

---

## 6a.8 `Trace/` — the human-readable event stream

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.Core/Trace/ITraceSink.cs` | `ITraceSink` | `:13` | Receives the ordered event stream |
| `src/OpdSimulator.Core/Trace/NullTraceSink.cs` | `NullTraceSink` | `:11` | Discards everything (non-trace runs) |
| `src/OpdSimulator.Core/Trace/TextWriterTraceSink.cs` | `TextWriterTraceSink` | `:14` | Writes one formatted line per event |
| `src/OpdSimulator.Core/Trace/TraceClock.cs` | `TraceClock` | `:15` | Renders simulation minutes as `HH:mm:ss` |
| `src/OpdSimulator.Core/Trace/TraceEvent.cs` | `TraceEvent` | `:31` | One point-in-time event plus state values |
| `src/OpdSimulator.Core/Trace/TraceEventType.cs` | `TraceEventType` | `:13` | Kinds of trace rows |
| `src/OpdSimulator.Core/Trace/TraceFormatter.cs` | `TraceFormatter` | `:29` | Fixed-column line rendering |
| `src/OpdSimulator.Core/Trace/TraceLevel.cs` | `TraceLevel` | `:16` | Minimal / Standard / Detailed / Debug |
| `src/OpdSimulator.Core/Trace/TraceRandomSource.cs` | `TraceRandomSource` | `:27` | Pass-through RNG observer |

The level ladder is documented as controlling **rendered text only**, never
the engine's event stream (`src/OpdSimulator.Core/Trace/TraceLevel.cs:6-16`).
That is what lets a rerun at `Debug` reproduce the same arithmetic as a
`Minimal` run. `TraceRandomSource` (`:27`) is the mechanism that lets the
trace show the exact uniform deviate the RNG supplied without consuming an
extra draw; it wraps an `IRandomSource` and records the last value.

`TraceFormatter` applies the level to columns and rows, and
`TextWriterTraceSink` applies it immediately (`:14`), which is why the CLI can
stream a trace to stdout while the run is still going.

---

## 6a.9 File coverage for this project

All 45 tracked files are covered above:

- `Analytics/` — 1
- `Calendar/` — 2
- `Distributions/` — 15
- `Engine/` — 6
- `Events/` — 3
- `Patients/` — 1
- `Queues/` — 1
- `Servers/` — 4
- `Stages/` — 3
- `Trace/` — 9

`git ls-files 'src/OpdSimulator.Core/**/*.cs' | wc -l` = 45.
