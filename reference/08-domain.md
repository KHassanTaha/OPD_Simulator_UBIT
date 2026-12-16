# Section 9 — Domain Model and Semantics

This section describes what the program believes about an outpatient
department, derived only from the code. Where the domain model is narrower
than the real clinic, that is stated as a property of the implementation.

## 9.1 The entities

| Concept | Type | Where | Meaning in the code |
|---|---|---|---|
| Patient | `Patient` | `src/OpdSimulator.Core/Patients/Patient.cs:15` | One arrival; carries id, arrival time, per-stage timestamps |
| Stage | `StageSpec` / `Stage` | `src/OpdSimulator.Core/Stages/StageSpec.cs:23`, `src/OpdSimulator.Core/Stages/Stage.cs:24` | A service point: name, `c` servers, rate μ, family |
| Server | `Server` | `src/OpdSimulator.Core/Servers/Server.cs:13` | One parallel service unit at a stage |
| Queue | `Queue` | `src/OpdSimulator.Core/Queues/Queue.cs:14` | FIFO waiting line, one per stage |
| Event | `Event` | `src/OpdSimulator.Core/Events/Event.cs:15` | Arrival or completion at a clock time |
| Session | `ClinicSession` | `src/OpdSimulator.Core/Calendar/ClinicSession.cs:31` | One operating day's arrival window |
| Calendar | `ClinicCalendar` | `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:29` | Which weekdays open, and the window |
| Network | `NetworkTopology` | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:28` | Ordered stages plus routing rules |

There is no `Appointment`, `Priority`, `Token`, `Renege` or `Schedule` type
anywhere in the tracked source. The token tab was removed from the shell and
the XAML says so (`src/OpdSimulator.App/Views/MainWindow.axaml:27-31`). A
description of the program that includes a working token generator is
describing planned work, not this code.

## 9.2 The clinic week

The calendar defaults are compile-time constants, not configuration:

| Constant | Value | Citation |
|---|---|---|
| Day length | 1,440 minutes | `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:32` |
| Arrival window opens | 08:15 | `:35` |
| Arrival window closes | 11:00 | `:38` |
| Open days | the clinic's default set | `:41` |
| Window length | `end − start` = 165 min | `:92` |

The 165-minute figure appears again in the data layer as
`FittingTimeUnits.SessionMinutes` (`src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:40`).
Two constants for one fact is a duplication; if the opening hours ever change,
both must change, and a test that only asserts one will miss the other.

Sessions are counted as **operating days, not calendar days**. The calendar
resolves the nth open day and steps over closed days
(`src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:130`); a 4-session run
started on Saturday spans five 1,440-minute blocks but reports four sessions
(`src/OpdSimulator.Core/Engine/Engine.cs:202-208`).

Arrivals are generated as one continuous stream and **admitted** only inside
an open window (`src/OpdSimulator.Core/Engine/Engine.cs:644`). A refused
arrival is counted, not silently dropped (`SimulationResult.NotAdmittedArrivals`,
`src/OpdSimulator.Core/Engine/SimulationResult.cs:98`).

## 9.3 The network

Stages are a serial chain. The canonical clinic order is
Reception → Screening → Doctor
(`src/OpdSimulator.Data/Preprocess/ClinicStageOrder.cs:21`), but the engine is
stage-count generic: it runs one stage, two stages or three from the same
loop, because routing is expressed as indices, not names.

### Routing probabilities

| Symbol | Meaning | Resolution order | Citation |
|---|---|---|---|
| `p_exit` | Probability a patient leaves after the exit stage | manual override → fitted → 0.4 default | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:404` |
| `p_bypass` | Probability a patient skips a stage and lands on the terminal stage | manual override → fitted → off | `:430` |

The exit stage is the one before the last when routing is on
(`src/OpdSimulator.App/Models/SimulationParameters.cs:202-204`). The bypass
skipped stage and destination are derived from the count alone
(`:219-230`): three stages → skip Screening (S=1), land on Doctor (D=2); two
stages → skip the front door at arrival (S=0), land on the second stage.

The relationship between the symbols and the flows is documented in
`NetworkTopology.EffectiveArrivalRate`
(`src/OpdSimulator.Core/Stages/NetworkTopology.cs:295-305`):

```text
2-stage:  λ_screening = λ₀ (1 − p_bypass)
          λ_doctor    = λ₀ p_bypass + λ₀ (1 − p_bypass)(1 − p_exit)

3-stage:  λ_reception = λ₀
          λ_screening = λ₀ (1 − p_bypass)
          λ_doctor    = λ₀ p_bypass + λ₀ (1 − p_bypass)(1 − p_exit)
```

The code computes these by propagating probability mass, not by applying a
single product (`:309-320`). That is the only form that expresses bypass
correctly.

### The admitted-load cap

The optional daily cap limits **Screening-bound admissions per session**
(`src/OpdSimulator.Core/Engine/Engine.cs:1199-1204`). A bypassed patient does
not consume a place (`:666`). The cap is configured in patients per session
and converted to a rate by dividing by the session length
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:184-187`); the
divisor comes from the calendar, never a literal.

## 9.4 The queueing model

### Base model

Each stage is an M/M/c queue by default: Poisson arrivals, exponential
service, `c` parallel servers, one FIFO queue. The traffic intensity is

```text
ρᵢ = λᵢ / (cᵢ μᵢ)
```

computed in `NetworkTopology.RhoFor`
(`src/OpdSimulator.Core/Stages/NetworkTopology.cs:422`).

A run is refused if any stage has ρ ≥ 1
(`src/OpdSimulator.Core/Engine/Engine.cs:257`, via
`NetworkTopology.Validate` `:448`). The refusal carries every offending stage
with its λᵢ, cᵢ, μᵢ and ρᵢ (`src/OpdSimulator.Core/Engine/UnstableSystemException.cs:14`,
`:40`).

### Beyond M/M/c

Service families other than exponential are supported per stage:

| Family | Parameterisation | Fitter |
|---|---|---|
| Exponential | mean | MLE |
| Deterministic | mean | direct |
| Normal | mean, std dev | MLE |
| Lognormal | mean, std dev of X | MLE on log |
| Gamma | shape, scale | method of moments |
| Uniform | min, max | observed range |

(`src/OpdSimulator.Core/Distributions/DistributionFamily.cs:9-23`;
`src/OpdSimulator.Data/Fitting/DistributionFitterFactory.cs:10`.)

The engine constructs one sampler per stage
(`src/OpdSimulator.Core/Engine/Engine.cs:304-306`), so a network can mix
families. The arrival process can also carry a spec
(`:313-318`), which is how a non-Poisson arrival pattern is simulated.

### Analytical reference

`AnalyticalModels` computes the closed-form predictions for M/M/c, M/G/c and
M/D/c (`src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:8`, `:81`). The
comparison is only meaningful in steady state, so the App refuses to compare
a run shorter than 100,000 minutes
(`src/OpdSimulator.App/Services/AnalyticalValidationService.cs:81`). That
threshold is a modelling judgement encoded as a constant, not a derived
quantity.

## 9.5 Metric definitions

Every metric below is computed from the same run state; the citations point
to the derivation, not to a display.

| Metric | Definition in code | Citation |
|---|---|---|
| Average wait per stage | total `start − stage arrival` ÷ patients served | `src/OpdSimulator.Core/Engine/Engine.cs:737-742` |
| Average queue length | time-integrated queue area ÷ operating time | `:464`, `:416-425` |
| Stage utilisation | busy server-time ÷ operating time | `src/OpdSimulator.Core/Servers/Server.cs:13`; `src/OpdSimulator.Core/Engine/Engine.cs:468` |
| Per-server utilisation | each server's own busy time ÷ operating time | `src/OpdSimulator.Core/Engine/Engine.cs:468-471` |
| Throughput | patients served ÷ operating time | `src/OpdSimulator.Core/Engine/StageMetrics.cs:47` |
| Average system time | sum of completed patients' end-to-end time ÷ completed | `src/OpdSimulator.Core/Engine/Engine.cs:859-860`, `:598` |
| Backlog at close | queue + in-service at the session's arrival close | `src/OpdSimulator.Core/Engine/Engine.cs:391-412` |
| Drain | last service end − close, clamped at 0 | `src/OpdSimulator.Core/Engine/Engine.cs:475-478` |
| Not admitted | arrivals generated and refused by the gate | `src/OpdSimulator.Core/Engine/Engine.cs:672`, `:1146` |

Two definitions are worth stating because they are easy to misread:

1. **Operating time is not the horizon.** It is the time from the first
   arrival to the last service end (`src/OpdSimulator.Core/Engine/Engine.cs:462-464`), summed per session
   for a calendar run. Using the horizon instead would dilute utilisation by
   the empty tail.
2. **Queue length is time-weighted, not an average of samples.** The area
   under the queue-length step function is accumulated between events
   (`:416-425`), and dividing by operating time gives the exact time average.
   The per-event samples exist for the chart, not for the metric.

## 9.6 Stability bands

`ρ` maps to three bands (`src/OpdSimulator.Core/Engine/StabilityVerdict.cs:7-16`):

| Band | Rule |
|---|---|
| Green | ρ < 0.9 |
| Amber | 0.9 ≤ ρ < 1.0 |
| Red | ρ ≥ 1.0 |

`StabilityClassifier.Classify` (`:79`) is a pure function and the thresholds
are named constants (`:63`). The red band is unreachable from the GUI because
the engine refuses ρ ≥ 1 and the Start gate blocks it, but it is implemented
so tests and hand-built `StageMetrics` can exercise it (`:43-55`).

## 9.7 Time and units

Internally the engine works in **minutes since the start of the run**, with
`t = 0` at the first arrival window's opening
(`src/OpdSimulator.Core/Engine/Engine.cs:194-196`, `:361`). The trace renders
that as a wall clock with seconds
(`src/OpdSimulator.Core/Trace/TraceClock.cs:15`).

User-facing units are a display concern:

- `TimeUnit` / `TimeUnits` in the App
  (`src/OpdSimulator.App/Models/TimeUnit.cs:16`, `:41`);
- `FittingTimeUnit` / `FittingTimeUnits` in Data
  (`src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:14`, `:37`).

Conversion to per-minute happens once, at the parameter boundary
(`ConfigPanelViewModel.ResolveMu`, `:2775-2807`). The fitted rates are already
per-minute and are never converted again.

## 9.8 What the model deliberately simplifies

These are visible as absences in the code:

| Real-clinic feature | Status in code |
|---|---|
| Appointments / scheduled arrivals | No type or field; arrivals are a Poisson stream (`src/OpdSimulator.Core/Engine/Engine.cs:361`, `:701`) |
| Priorities | One FIFO per stage (`src/OpdSimulator.Core/Queues/Queue.cs:14`) |
| Reneging / abandonment | No path removes a waiting patient except service |
| Balking | Only the calendar gate and the daily cap refuse admission (`src/OpdSimulator.Core/Engine/Engine.cs:644-672`) |
| Token issuance | No token type; tab removed (`src/OpdSimulator.App/Views/MainWindow.axaml:27-31`) |
| Staff shifts within a day | One window per open day (`src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:35-38`) |
| Multiple clinics / parallel specialties | One serial chain (`src/OpdSimulator.Core/Stages/NetworkTopology.cs:28`) |

A viva answer that claims any of these is implemented would be contradicted
by the source. They are legitimate future work, not hidden features.

## 9.9 Domain invariants

The code enforces these, and a change that breaks one is a defect:

1. **A stage has at least one server and a positive rate**
   (`StageSpec` constructor, `src/OpdSimulator.Core/Stages/StageSpec.cs:36`).
2. **`p_exit` and `p_bypass` are in `[0, 1)`**; the topology refuses
   otherwise (`NetworkTopology.Validate`, `:448`).
3. **Every stage is stable (ρ < 1) or the run is refused**
   (`src/OpdSimulator.Core/Engine/Engine.cs:257`).
4. **The stage list and the per-stage parameter lists have equal length**
   (`SimulationCoordinator.RequirePerStageList`, `:362`).
5. **A bypass destination is strictly after the skipped stage**
   (`NetworkTopology` constructor parameter documentation, `:47-50`).
6. **Units are per minute at the engine boundary** (`src/OpdSimulator.Core/Engine/EngineConfig.cs:46-52`;
   `src/OpdSimulator.Core/Stages/StageSpec.cs:100`).
