# Viva Study Guide — RNG, Priority Scheduling, and the 3-Stage OPD Model

Revision notes for the OPD Clinic Queue Simulator. Everything below matches the
implementation in `src/OpdSimulator.Core` (Engine, Distributions, Queues, Stages).

---

## 1. Random Number Generation and Time Generation

### 1.1 One seeded stream

The whole run uses **one random stream**, injected into the engine as
`IRandomSource` (`Distributions/IRandomSource.cs`).

- `SeededRandomSource` wraps `System.Random`; at the start of every run the
  engine calls `SetSeed(seed)` (default seed **42**).
- `TraceRandomSource` wraps that source passively: it forwards every draw
  unchanged and records draw numbers for the trace. Attaching a trace does not
  change results.
- Every sampler consumes `NextDouble()` → `U ~ Uniform[0, 1)`.
- Consequence: **same seed + same configuration ⇒ same U sequence ⇒ same event
  order ⇒ same output**. The FEL tie-break is also fixed (Section 3), so
  reproducibility does not depend on dictionary or insertion order.

`MathNet.Numerics` is used for non-exponential families, through
`MathNetRandomAdapter : Random`, which overrides every `Random` method to
forward to the same `IRandomSource`. So MathNet does not introduce a second
hidden generator.

### 1.2 Core formula: exponential variates

Exponential is the default arrival and service family, implemented by hand
(`ExponentialSampler`, `ExponentialDistributionSampler`).

If `X ~ Exponential(rate λ)`, then
`F(x) = 1 − e^(−λx)` for `x ≥ 0`, `E[X] = 1/λ`, `Var[X] = 1/λ²`.

**Inverse-CDF transform:**

```
U = F(X) = 1 − e^(−λX)
⇒ e^(−λX) = 1 − U
⇒ X = −ln(1 − U) / λ
```

Because `1 − U` has the same uniform distribution as `U`, the simulator uses:

```
X = −ln(U) / λ          λ = rate (events per minute)
  = −mean · ln(U)       mean = 1/λ
```

- `U == 0` would give `+∞`; it is clamped to `double.Epsilon` (in practice
  `Random.NextDouble()` is in `[0, 1)`, so zero is astronomically unlikely).
- For **inter-arrival times**, rate = `λ₀` (e.g. 0.5 patients/min), mean gap
  `1/λ₀` minutes.
- For **service times** at a stage, rate = `μ` (per server), mean service
  `1/μ` minutes.
- Worked example: `λ = 0.5`, `U = 0.40` ⇒ `X = −ln(0.40)/0.5 = 1.833` min.

### 1.3 Other families (`DistributionSamplerFactory`)

| Family | Parameterisation / formula | Sampler |
|---|---|---|
| Exponential | mean `m`, rate `λ = 1/m`; `X = −ln(U)/λ` | hand-written inverse CDF |
| Deterministic | always returns `Mean`; consumes **no** RNG draw | `DeterministicSampler` |
| Normal | mean `μ`, sd `σ` | MathNet `Normal` |
| Lognormal | specified by mean/sd of `X`; converts `σ_ln² = ln(1 + (sd/mean)²)`, `μ_ln = ln(mean) − σ_ln²/2` | MathNet `LogNormal` |
| Gamma | shape `k`, scale `θ`; converts to MathNet rate `β = 1/θ`; mean `kθ`, var `kθ²` | MathNet `Gamma` |
| Uniform | `[Min, Max)`, mean `(Min+Max)/2`, var `(Max−Min)²/12` | MathNet `ContinuousUniform` |

A configured arrival family is sampled with the same factory path. Negative or
non-positive inter-arrival draws (possible with Normal) are rejected and
redrawn (`NextPositiveArrival`, max 1000 attempts), which truncates the arrival
distribution at zero rather than moving the clock backwards.

### 1.4 When each draw happens (draw order matters)

Samplers are constructed once at the start of a run; **construction consumes no
draws**. During the event loop:

1. **Seed** set; first event is `Arrival(patient 1, t = 0)` scheduled
   **without a draw**. The first inter-arrival gap produces patient 2, etc.
2. **On an Arrival event at clock `t`:**
   - If priorities are enabled, draw the patient's class from the weights
     (Section 2). Otherwise priority = 1.
   - Apply the calendar/cap admission gate. A rejected arrival still exists as
     a draw and still advances the arrival stream.
   - If an idle server exists (and no preemption), start service now; otherwise
     enqueue the patient.
   - Draw the **next inter-arrival** `X` from the arrival sampler and schedule
     the next Arrival at `t + X` only if `t + X < stopTime`.
     - Horizon/diagnostic mode: `stopTime = horizonMinutes`.
     - Calendar mode: stream runs across 24-hour day blocks; admissions are
       gated to open days and `08:15–11:00` (`165` operating min), starting on
       the selected weekday (default Monday; open Mon–Thu and Sat). Optional
       daily cap admits at most that many per session.
   - After arrivals stop at close, the clock continues draining patients
     already admitted; no new arrivals are created.
3. **When service actually starts** (`StartService`):
   - Draw `S` from that stage's sampler (`μ` gives mean `1/μ`); schedule the
     completion event `StageEnd` at `t + S`.
   - A patient who waits is not sampled until a server frees and picks them.
   - A **preempted/resumed** patient reuses `RemainingService`; **no new service
     draw** is made on resume.
4. **On completion** (`HandleServiceEnd`):
   - At the exit stage (default Screening, index 1), draw one `U` and compare
     with `p_exit`: `U < p_exit` ⇒ leave; otherwise route to next stage. This
     is independent Bernoulli thinning.
   - Reception always routes to Screening; the last stage always exits.
5. **Idle-server choice** (`RandomIdleSelection`):
   - exactly one idle server ⇒ deterministic pick, **no draw**;
   - ≥ 2 idle ⇒ one draw, uniform index among idle servers.
   - Preemption victim selection is deterministic (no draw).
6. **Priority draw** (when enabled): one uniform per generated arrival.

Because all draws share one stream, changing a family or enabling an event
that consumes draws shifts every later draw. Reproducibility is guaranteed for
the same seed and same configuration, not across different configurations.

---

## 2. Queue Priority: FIFO, Non-Preemptive, Preemptive

Code: `Queues/Queue.cs`, `Queues/QueueDiscipline.cs`, `Engine/Engine.cs`
(`DrawPriority`, `TryPreempt`, `StartService`, `HandleServiceEnd`).

### 2.1 How priority is set up in the simulator

- **Default:** priority handling is **disabled**. `PriorityWeights` is empty,
  every patient gets `Priority = 1`, and the UI sends every stage as **FIFO**.
  This is the standard 3-stage OPD case.
- **Enable priority handling** in the Stages/Model configuration:
  - Enter 1–10 comma-separated relative weights, e.g. default text
    `0.2,0.3,0.5` = 20% priority 1, 30% priority 2, 50% priority 3.
    Weights are non-negative finite numbers with positive total; they are
    effectively normalised by their sum.
  - Or tick **Use uploaded CSV priority frequencies**: each CSV row must have
    an integer priority 1–10 (1 highest); the engine builds weights from the
    observed counts. This supplies the **empirical class mix** of generated
    patients — it does not replay historical arrival times.
  - **Priority 1 is highest**; larger numbers are lower priority. The class is
    assigned at external arrival and follows the patient through all stages.
  - Each stage independently chooses its queue discipline:
    `Fifo`, `NonPreemptive`, or `Preemptive`. Mixed networks are allowed
    (e.g. Reception preemptive, Screening non-preemptive, Doctor FIFO).
- **Priority draw:** `R = U · Σw`. Walk weights in order, subtracting each;
  the first class where the running remainder goes negative is chosen
  (`index + 1`). That is inverse-CDF sampling over the class probabilities.
  If weights are empty, returns 1.
- When priority handling is disabled, the UI forces `StageDisciplines` to
  FIFO (even if a stage row remembers another choice).

### 2.2 Queue structure and common rules

- **One unlimited waiting queue per stage**, shared by all `c` parallel
  servers at that stage.
- Queue stores `Patient` objects in a `LinkedList<Patient>`.
- `Enqueue` decides position; `Dequeue` always takes the front; whenever a
  server finishes service it immediately pulls the queue front if non-empty.
- **Equal priority is always FIFO** within that priority: each patient gets a
  monotonically increasing `StageArrivalOrder` when it arrives at the stage.
  Ordering key is `(Priority ascending, StageArrivalOrder ascending)`.
- An arrival finding an idle server starts service immediately; priority only
  matters when the patient must wait (or in preemptive mode, can displace a
  lower-priority service).

### 2.3 The three disciplines

| Discipline | Queue order on enqueue | Interrupts service? | Effect |
|---|---|---|---|
| **FIFO** | Always appended to tail; priority ignored for ordering | No | Pure first-come, first-served. Priority values may still be recorded and reported, but they do not change service order. |
| **NonPreemptive** | Inserted before the first lower-priority patient (and after all same-priority patients already waiting); stable by priority then arrival order | No | Higher priority overtakes **waiting** patients but must wait for the patient currently in service to finish. Classic non-preemptive priority queue. |
| **Preemptive** (preemptive-resume) | Same priority-ordered insertion as NonPreemptive | Yes, strictly higher priority can interrupt a busy lower-priority server | Higher priority starts immediately; victim is re-queued with its remaining work saved and later resumes where it stopped. |

### 2.4 Preemptive-resume algorithm in detail

`TryPreempt(arriving, stage, clock, ...)` runs before enqueueing, both at
external arrival and when routed to a later stage. It returns false unless:

1. `stage.Discipline == Preemptive`.
2. The stage has **no idle server** (if a server is free, just start service).
3. **No patient at this stage has a completion due at exactly `clock`.**
   Arrival events sort before completion events at the same timestamp; returning
   false lets the due completion finish normally, free its server, and pull the
   queue front (including the new arrival) without an unnecessary interruption.
4. There is a busy patient at this classic stage with `Priority` numerically
   **greater** than the arriving patient's priority (i.e. strictly lower
   priority) whose scheduled end time is after `clock`.

Victim choice:
- among eligible busy patients at this stage, pick the **lowest priority**
  (largest numeric `Priority`);
- tie-break by **lowest server index**.

Interruption sequence:
1. `victim.RemainingService = victim's completion time − clock`.
2. `victim.InterruptedAt = clock`, increment `victim.Interruptions`.
3. Remove victim from `inService` / `patientServer` and retire its active
   completion event (`_activeEnds`); its old FEL event remains in the heap but
   is **ignored as stale** when popped (engine checks the event instance).
4. Close the victim's busy segment; mark server interrupted/free.
5. Re-enqueue victim into the same stage queue. Because queue ordering is
   `(Priority, StageArrivalOrder)` and the victim keeps its **original**
   `StageArrivalOrder`, it stays ahead of later arrivals with the same priority.
6. Start the higher-priority arriving patient on the freed server immediately.

Resume later:
- When a server becomes free, it dequeues the front by priority/order.
- `StartService` sees `RemainingService` is set and uses it instead of drawing
  a new service time; it adds the wait from `InterruptedAt` to `clock`,
  clears `RemainingService`, and schedules completion at `clock + remaining`.
- The patient's total wait includes every queue interval caused by
  interruption; total service work is conserved (preemptive-**resume**, not
  preemptive-repeat). Only the original service episode consumed a service
  RNG draw.

### 2.5 Cases the simulator can run

1. **Priority disabled (default OPD):** all priority 1; every stage FIFO;
   `PriorityStatistics` has no classes. This is standard FCFS tandem queues.
2. **Enabled, all stages FIFO:** classes are drawn and tracked per class, but
   service order remains arrival order. Useful to show priority labels without
   changing queue behaviour.
3. **Enabled, non-preemptive stage(s):** high priority jumps waiting lower
   priority patients only; current service is never cut short.
4. **Enabled, preemptive stage(s):** high priority can arrive mid-service and
   displace lower priority; victim resumes remaining work later. May happen
   repeatedly; each interruption increments `Interruptions` and adds to that
   patient's waiting time.
5. **Mixed per-stage discipline:** any of FIFO / NonPreemptive / Preemptive on
   each of the one-to-three stages independently.
6. **CSV empirical priorities:** weights derived from uploaded priority
   frequencies (all rows must carry a valid priority); otherwise same as above.

Reporting notes:
- Priority statistics are grouped by class over **completed** patients for
  averages; arrivals/blocked include refused demand. `Wq` includes interruption
  delays. `Priority 1 highest` is printed in the calculations/report.
- The analytical M/M/c comparison is refused when priority scheduling is in use
  on non-FIFO stages (Erlang-C assumes FCFS; a priority queue violates it).

---

## 3. Kendall Notation and the Default 3-Stage FIFO OPD Model

### 3.1 Kendall notation

Full Kendall form: `A / S / c / K / N / D`

- `A` = inter-arrival time distribution (`M` = exponential/Markovian,
  `D` = deterministic, `G` = general).
- `S` = service time distribution (same codes).
- `c` = number of parallel servers.
- `K` = system capacity (waiting + in service); omitted ⇒ infinite.
- `N` = calling population; omitted ⇒ infinite.
- `D` = queue discipline; omitted ⇒ FCFS/FIFO.

So `M/M/1` is shorthand for `M/M/1/∞/∞/FCFS`: Poisson arrivals, exponential
service, one server, unlimited queue, infinite population, FCFS.

### 3.2 The clinic topology (reference brief configuration)

Stages in series: **Reception → Screening → Doctor**, with Bernoulli exit
after Screening with probability `p_exit`.

Reference configuration from the course brief / validation gate:

- `λ₀ = 0.5` patients/min external arrival rate
- `c = (1, 2, 3)`, `μ = (0.8, 0.6, 0.4)` per server per minute
- `p_exit = 0.4` after Screening
- Exponential inter-arrivals and exponential service at every stage
- FIFO at every stage, priority disabled
- Default seed 42; default run is one clinic day of 165 operating minutes
  (08:15–11:00) with drain afterwards.

Per-station Kendall notation (because stages differ in servers):

| Stage | Notation (full) | Meaning |
|---|---|---|
| Reception | `M/M/1/∞/∞/FIFO` | one server |
| Screening | `M/M/2/∞/∞/FIFO` | two parallel servers sharing one queue |
| Doctor | `M/M/3/∞/∞/FIFO` | three parallel servers sharing one queue |

The **network** is not a single `M/M/c`: it is a **feed-forward tandem
(Jackson) network of M/M/c nodes with probabilistic routing after Screening**:
`M/M/1 → M/M/2 → (exit with p_exit | continue) → M/M/3`.
If all server counts are left at 1, the same structure is three `M/M/1`
stages in tandem; the reference clinic uses 1, 2, 3.

### 3.3 Effective arrival rates and stability

Reception and Screening see the full external stream. After Screening, each
patient independently exits with probability `p_exit`; a Poisson stream thinned
by independent Bernoulli trials is still Poisson with thinned rate, so:

```
λ_Reception = λ₀
λ_Screening = λ₀
λ_Doctor    = λ₀ · (1 − p_exit)
```

Traffic intensity per stage:

```
ρ_i = λ_i / (c_i · μ_i)        must satisfy ρ_i < 1
```

With reference numbers:

```
ρ_Reception = 0.5 / (1 × 0.8) = 0.625
ρ_Screening = 0.5 / (2 × 0.6) = 0.4167
ρ_Doctor    = 0.3 / (3 × 0.4) = 0.25
```

The simulator validates every stage and refuses the run if any `ρ_i ≥ 1`: in
that case that queue grows without bound, no steady state exists, and the
analytical formulas are invalid.

### 3.4 Queueing theory behind the default model

Per-stage M/M/c assumptions:
- Poisson arrivals (exponential i.i.d. gaps), rate `λ_i`;
- exponential i.i.d. service times, rate `μ` per server;
- `c` identical parallel servers sharing **one** unlimited queue;
- infinite population, no balking/reneging, FCFS;
- no feedback/rework loops; network is feed-forward.

Under these assumptions (Jackson network theorem), each station in steady
state behaves as an independent M/M/c queue with its own `λ_i`, and the joint
state has product form. Burke's theorem says the departure process of an
M/M/c queue in steady state is Poisson with the same rate; Bernoulli splitting
after Screening preserves Poisson-ness for the Doctor stream. This is why the
three stages can be analysed one by one using Erlang-C formulas.

**M/M/c steady-state formulas** (let `a = λ/μ` offered load, `c` servers,
`ρ = a/c < 1`):

```
P0 = [ Σ_{n=0}^{c−1} aⁿ/n!  +  a^c / (c! (1 − ρ)) ]⁻¹

P(wait) = Erlang-C = [ a^c / (c!(1 − ρ)) ] / [ Σ_{n=0}^{c−1} aⁿ/n! + a^c/(c!(1 − ρ)) ]

Lq = P(wait) · ρ / (1 − ρ)
Wq = Lq / λ
W  = Wq + 1/μ
L  = λ · W = Lq + a
```

For `c = 1` (M/M/1), these collapse to:

```
P0 = 1 − ρ,   Lq = ρ²/(1 − ρ),   Wq = ρ/(μ − λ),
W = 1/(μ − λ),   L = ρ/(1 − ρ)
```

Little's Law (`L = λW`, `Lq = λWq`) is used by the simulator's metrics and the
analytical comparison widget.

**Viva caution:** these are **steady-state** results. The default one-day
clinic run is a finite 165-minute session starting empty (transient) and
drains after close, so simulated short-day metrics can differ strongly from
steady-state formulas. The app's analytical validation guard requires a long
horizon (≥ 100,000 minutes) before comparing. Simulation is still the right
tool for transient, capped, calendar-driven schedules.

### 3.5 Model elements

**Entities — patients**
Each patient is one entity moving through the serial network. Key attributes:

| Attribute | Meaning |
|---|---|
| `Id` | sequential unique identifier |
| `Priority` | class 1 highest; constant across the network; 1 when disabled |
| `SystemArrivalTime` | first external arrival clock time |
| `ArrivalTime` | time joined the current stage queue |
| `StageIndex` | 0 Reception, 1 Screening, 2 Doctor |
| `StageArrivalOrder` | per-stage arrival sequence; tie-break for equal priority and preserved across preemption |
| `ServiceStartTime` / `ServiceEndTime` | current stage service milestones |
| `RemainingService` | saved remaining work after interruption (null before first service or after resume) |
| `InterruptedAt` | clock time when interrupted/re-queued |
| `StageWait`, `TotalWait` | waiting time accumulation (includes interruption gaps) |
| `Interruptions` | count of service interruptions |

**Resources — servers and queues**
- Each stage has `c_i` parallel `Server` objects (`IsBusy`, busy intervals,
  per-server utilisation) and exactly one `Queue`.
- Queue capacity is unlimited (implicit `∞`); discipline FIFO by default.
- Queues are per stage, shared by all servers in that stage.

**Events and Future Event List (FEL)**
- Four scheduled event types (`EventType` enum): `Arrival` (0),
  `ReceptionEnd` (1), `ScreeningEnd` (2), `DoctorEnd` (3). Stage `i` completes
  via event type `i + 1`.
- FEL is a binary min-heap (`PriorityQueue<Event, Event>`) ordered by
  `(Time, Type, PatientId)` ascending. At equal time: arrivals happen before
  service completions; earlier stage completions before later; then lower
  patient id. This makes the event sequence deterministic.
- `StartService`, `Route`, `Exit`, `Interrupt` are state transitions/trace
  rows performed inside event handlers, not independent FEL event types.
- Each service start schedules exactly one completion event; preemption retires
  the old completion (stale event ignored) and schedules a new completion for
  the resuming patient.

**State variables / simulation elements**
- Simulation clock `t` (minutes), advancing by jumping directly from event to
  event (not fixed time steps).
- FEL contents, per-stage queues, per-server busy/idle state, patients in
  service, per-stage observed arrivals, waiting-time sums, time-integrated
  queue length (for `Lq`), busy-time areas (for utilisation), completed count,
  exit times, generated inter-arrival and service sample lists.
- Calendar gate (open weekdays, 165-minute windows, optional daily cap) and
  exit probability for routing.

### 3.6 Default 3-stage FIFO run — entity lifecycle

1. `t = 0`: first patient arrives (no initial gap draw). Future gaps are drawn
   as exponential with rate `λ₀`.
2. Patient enters Reception (`M/M/1`). If server idle, service starts and an
   exponential service time `S ~ Exp(μ_R)` is drawn; completion scheduled as
   `ReceptionEnd`. Otherwise patient queues (FIFO).
3. At `ReceptionEnd`, patient always routes to Screening queue and is serviced
   by an idle Screening server (`M/M/2`), with `S ~ Exp(μ_S)` drawn at start.
4. At `ScreeningEnd`, draw `U`; if `U < p_exit` patient exits the system,
   otherwise routes to Doctor (`M/M/3`), where `S ~ Exp(μ_D)` is drawn at
   start.
5. At `DoctorEnd`, patient exits and is counted served. Total time in system =
   exit clock − `SystemArrivalTime`; wait = queue delays at each visited stage.
6. Events are processed until the FEL is empty after the arrival stop time:
   after the horizon/close, admitted patients finish their current and queued
   service (drain); no new external arrivals are scheduled.

In one-line viva form: **external Poisson arrivals → FIFO M/M/1 Reception →
FIFO M/M/2 Screening → Bernoulli exit with p_exit, otherwise FIFO M/M/3
Doctor → exit**, with priority disabled and all randomness drawn from one
seeded stream.

### 3.7 Likely viva one-liners

- **How do you generate exponential times?** Inverse CDF: `X = −ln(U)/λ`, from
  `U ~ Uniform[0,1)`; mean `1/λ`, variance `1/λ²`.
- **Why reproducible?** One seeded `IRandomSource`, fixed draw order, and
  deterministic FEL tie-break `(time, event type, patient id)`.
- **Does every patient consume a service draw?** Only when a new service
  episode starts; resumed preemptive service reuses remaining work.
- **What is the default Kendall model?** Per stage:
  `M/M/1 → M/M/2 → M/M/3` (all `∞/∞/FIFO`) in series, with Bernoulli exit
  after Screening. The network is a feed-forward Jackson tandem, not one
  single M/M/c.
- **What is the doctor arrival rate?** `λ₀(1 − p_exit)` because of independent
  thinning after Screening.
- **FIFO vs non-preemptive priority vs preemptive priority?** FIFO ignores
  priority ordering; non-preemptive lets priority overtake only waiting
  patients; preemptive-resume lets strictly higher priority interrupt a busy
  lower-priority patient, saving remaining service time and preserving the
  victim's original equal-priority queue position.
- **Why is priority 1 highest?** Convention in this simulator and
  `Patient.Priority`; weights are listed highest class first.
- **Why refuse ρ ≥ 1?** Unstable queue grows unbounded; no steady state.
- **Why can a 165-minute simulation differ from Erlang-C?** Erlang-C is
  steady state; the single clinic day is a finite transient run starting empty.
- **What assumptions break analytical formulas?** Non-exponential service or
  arrivals, priority/FIFO violation, finite session transient, caps/calendar
  gating, dependence or feedback.

### 3.8 Source map for revision

| Topic | File |
|---|---|
| Seeded source / adapters | `Distributions/SeededRandomSource.cs`, `MathNetRandomAdapter.cs` |
| Samplers / factory | `Distributions/*Sampler.cs`, `DistributionSamplerFactory.cs` |
| Engine loop, draws, routing | `Engine/Engine.cs` |
| Events / FEL ordering | `Events/Event.cs`, `Events/FEL.cs`, `Events/EventType.cs` |
| Patient attributes | `Patients/Patient.cs` |
| Queue ordering / discipline | `Queues/Queue.cs`, `Queues/QueueDiscipline.cs` |
| Stage / topology / ρ | `Stages/Stage.cs`, `StageSpec.cs`, `NetworkTopology.cs` |
| Priority setup in UI | `App/ViewModels/ConfigPanelViewModel.cs`, `App/Services/SimulationCoordinator.cs` |
| Priority tests | `tests/OpdSimulator.Core.Tests/PriorityNetworkTests.cs` |
