# Viva Feature Map — Taha: Core Simulation Engine and Priority Extensions

This sheet maps every feature in **Section 5 (Taha)** of
`AI_ASSISTANCE_AND_PROMPT_RECORD.md` to its exact implementation lines in
`src/OpdSimulator.Core` and the supporting checks in `src/OpdSimulator.App`.
Each entry gives the feature name, the code file(s) and line numbers, and a
4–5 line explanation you can say in the viva.

Line numbers were verified against the current source on 2026-12-24.

---

## Feature index

| # | Feature | Main source file(s) |
|---|---|---|
| 1 | Discrete-event engine foundation | `Engine/Engine.cs`, `Events/Event.cs`, `Events/FEL.cs`, `Patients/Patient.cs`, `Queues/Queue.cs`, `Servers/Server.cs`, `Distributions/SeededRandomSource.cs` |
| 2 | Generic multi-stage network | `Stages/NetworkTopology.cs`, `Stages/StageSpec.cs`, `Stages/Stage.cs`, `Engine/Engine.cs` |
| 3 | Exit routing after screening | `Stages/NetworkTopology.cs`, `Engine/Engine.cs`, `Patients/Patient.cs` |
| 4 | Clinic calendar and operating sessions | `Calendar/ClinicCalendar.cs`, `Calendar/ClinicSession.cs`, `Engine/Engine.cs` |
| 5 | Initial patient admission and FIFO flow | `Engine/Engine.cs`, `Patients/Patient.cs`, `Queues/Queue.cs` |
| 6 | Event logging and traceability | `Trace/TraceEvent.cs`, `Trace/TraceEventType.cs`, `Trace/TraceLevel.cs`, `Trace/ITraceSink.cs`, `Trace/TraceRandomSource.cs`, `Engine/Engine.cs` |
| 7 | Engine statistics collection | `Engine/Engine.cs`, `Engine/SimulationResult.cs`, `Engine/StageMetrics.cs`, `Engine/PatientRecord.cs`, `Servers/Server.cs` |
| 8 | Stability refusal and bounds | `Stages/NetworkTopology.cs`, `Engine/Engine.cs`, `Engine/UnstableSystemException.cs`, `Servers/Server.cs` |
| 9 | Priority scheduling | `Queues/QueueDiscipline.cs`, `Queues/Queue.cs`, `Engine/Engine.cs`, `Stages/StageSpec.cs`, `Stages/NetworkTopology.cs` |
| 10 | Stage limit and connected-network integrity | `Stages/NetworkTopology.cs`, `Engine/Engine.cs`, `Engine/StageMetrics.cs`, plus App boundary checks |
| 11 | Analytical boundary conditions | `Engine/SimulationResult.cs`, `Stages/NetworkTopology.cs`, `Stages/StageSpec.cs`, `Engine/StageMetrics.cs`, App `AnalyticalValidationService.cs` |
| 12 | Reproducibility and fairness checks | `Distributions/SeededRandomSource.cs`, `Distributions/MathNetRandomAdapter.cs`, `Trace/TraceRandomSource.cs`, `Servers/RandomIdleSelection.cs`, `Engine/Engine.cs` |

---

## 1. Discrete-Event Engine Foundation

**Feature:** Event list, simulation clock in minutes, patient entities, FIFO queues, servers, and seeded random streams.

**Code:**
- `src/OpdSimulator.Core/Events/Event.cs:44-57` — deterministic event ordering
- `src/OpdSimulator.Core/Events/FEL.cs:14-49` — future event list (priority queue)
- `src/OpdSimulator.Core/Engine/Engine.cs:406-515` — event loop and clock advance
- `src/OpdSimulator.Core/Patients/Patient.cs:15-50` — patient state
- `src/OpdSimulator.Core/Queues/Queue.cs:35-49` — queue insertion (FIFO / priority)
- `src/OpdSimulator.Core/Servers/Server.cs:43-74` — busy/idle service state
- `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:12-35` — seeded stream

**Viva explanation:**
- The engine keeps one future event list (`FEL`, backed by a priority queue) and one simulation clock in minutes. Each iteration pops the earliest event, ignores any stale interrupted completion, moves the clock to the event time, and processes it (`Engine.cs:406-426`).
- Events compare by time, then event type, then patient ID, so simultaneous events always process in the same deterministic order — arrivals before service completions, earlier stages before later ones (`Event.cs:44-57`, `EventType.cs:7-12`).
- Patients are single objects carrying an ID, arrival time, stage, priority, wait totals, and remaining service; each stage owns one queue and its parallel `Server` objects, which track busy time, served count, and busy/idle state (`Patient.cs`, `Queue.cs`, `Server.cs`).
- Randomness enters through one injected seeded source, and exponential samples use the inverse-CDF formula `-ln(U)/rate` (`SeededRandomSource.cs:29-35`, `ExponentialSampler.cs:30-39`). The loop stops only when the event list is empty, so service already in progress finishes.

---

## 2. Generic Multi-Stage Network

**Feature:** N-stage generic design supporting one to three configured stages, with configurable server counts and per-stage service distributions; standard clinic flow is Reception → Screening → Doctor.

**Code:**
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:46-67,141-148` — ordered stage list and topology properties
- `src/OpdSimulator.Core/Stages/StageSpec.cs:37-121` — per-stage name, server count, service rate, and service distribution
- `src/OpdSimulator.Core/Stages/Stage.cs:33-71` — runtime queue and parallel servers per stage
- `src/OpdSimulator.Core/Engine/Engine.cs:313-341` — one runtime stage and one sampler per stage
- `src/OpdSimulator.Core/Engine/Engine.cs:1064-1068` — stage index maps to completion event type
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:259-260` — stage factory with routing-derived λᵢ

**Viva explanation:**
- `NetworkTopology` holds an ordered list of one to three `StageSpec`s. Each stage defines its name, number of parallel servers `c`, service rate `μ`, and an optional service-time distribution (the default is exponential with mean `1/μ`).
- The engine treats every stage the same way: it creates one runtime `Stage` (a queue plus `c` servers) and one service sampler per stage from that stage's effective distribution, so M/M/c, M/D/c, or mixed per-stage families run through the same loop (`Engine.cs:313-341`).
- Stage `i` completes through event type `i + 1` (ReceptionEnd, ScreeningEnd, DoctorEnd), which lets the loop handle any 1–3 stage network without special cases (`Engine.cs:1064-1068`).
- When a server is idle it is selected uniformly at random — avoiding a wasted draw when only one is free — and the same patient object is passed to the next stage (`Engine.cs:773-776`, `RandomIdleSelection.cs:20-47`).

---

## 3. Exit Routing After Screening

**Feature:** Apply exit probability after Screening; carry patient identity through stages.

**Code:**
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:37-67,144-148` — exit stage index and p_exit validation
- `src/OpdSimulator.Core/Engine/Engine.cs:914-948` — exit draw, completion, and routing decision
- `src/OpdSimulator.Core/Engine/Engine.cs:972-1009` — `RouteTo` advances the patient to the next stage
- `src/OpdSimulator.Core/Patients/Patient.cs:115-127` — `AdvanceToStage` preserves identity and system arrival time
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:192-237` — expected flow propagation using p_exit

**Viva explanation:**
- After a stage finishes (when it is not the last stage), the engine checks whether that stage is the configured `ExitStageIndex` (Screening, index 1). If so, it draws one uniform `U` and the patient exits when `U < p_exit` (`Engine.cs:919-927`).
- If the patient continues, `RouteTo` calls `AdvanceToStage` on the same `Patient` object: the ID and `SystemArrivalTime` stay unchanged, while the stage arrival clock, wait, remaining service, and milestone fields reset for the new stage (`Patient.cs:115-127`).
- The last stage always exits; a single-stage network disables probabilistic exit (`ExitStageIndex = -1`). `p_exit` must be in `[0, 1)` and, when positive, point to an existing stage (`NetworkTopology.cs:59-62`).
- The expected-rate calculation forwards only `1 − p_exit` of the flow past the exit stage, which is why Doctor's expected λ is `λ₀·(1 − p_exit)` (`NetworkTopology.cs:200-218`).

---

## 4. Clinic Calendar and Operating Sessions

**Feature:** 165 operating minutes from 8:15–11:00 AM; open Monday–Thursday and Saturday; skip Friday/Sunday without counting them as sessions; services in progress finish after close; stop admission at daily cap or close; support single-day and multi-day horizons.

**Code:**
- `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:32-44,92` — day length, 8:15–11:00 window, open weekdays, 165-minute duration
- `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:130-174` — session enumeration and end-exclusive arrival window
- `src/OpdSimulator.Core/Calendar/ClinicSession.cs:31` — session ordinal, block index, weekday
- `src/OpdSimulator.Core/Engine/Engine.cs:249-264,307` — calendar run entry and gate construction
- `src/OpdSimulator.Core/Engine/Engine.cs:1177-1201,1286-1338` — session state, resets, window admission, daily cap
- `src/OpdSimulator.Core/Engine/Engine.cs:422-454,882-893` — session attribution, backlog capture, service-end bookkeeping
- `src/OpdSimulator.Core/Engine/Engine.cs:675-682,707-718` — per-session result fields

**Viva explanation:**
- `ClinicCalendar` defines a 1440-minute day block, a 165-minute arrival window from 8:15 (495) to 11:00 (660), and open days Monday–Thursday and Saturday. `EnumerateSessions` walks calendar blocks and adds only open days, so a closed Friday or Sunday consumes calendar time but never counts as a requested session (`ClinicCalendar.cs:32-44,130-147`).
- Each `ClinicSession` stores both its 1-based ordinal (what the user calls "day n") and its calendar `BlockIndex`, so per-session results cannot accidentally include a closed day (`ClinicSession.cs:25-31`).
- `IsInArrivalWindow` returns true only on an open weekday inside `[start, end)` — 11:00 exactly is closed. The Poisson arrival stream keeps generating demand, but `CalendarGate.TryAdmit` refuses arrivals outside the window or after the Screening cap, counts them in `NotAdmittedArrivals`, and records them as blocked patients (`ClinicCalendar.cs:163-174`, `Engine.cs:741-755,1322-1337`).
- Admitted patients keep receiving service after closing time; the run drains to the last completion. Backlog and drain minutes are captured per session at close, the daily admission counters reset only when moving to a new operating session, and services never get cut off at the close (`Engine.cs:433-454,537,639-648,882-893,1286-1300`).

---

## 5. Initial Patient Admission and FIFO Flow

**Feature:** Assign each admitted patient an identity and record; preserve first-come-first-served ordering in FIFO queues.

**Code:**
- `src/OpdSimulator.Core/Engine/Engine.cs:741-782` — admission gate, patient creation, start service or queue
- `src/OpdSimulator.Core/Engine/Engine.cs:759-761,986` — patient identity and stage arrival order
- `src/OpdSimulator.Core/Patients/Patient.cs:23-32,53-59` — ID, arrival time, priority
- `src/OpdSimulator.Core/Queues/Queue.cs:14-21,35-63` — FIFO / priority enqueue and dequeue
- `src/OpdSimulator.Core/Queues/QueueDiscipline.cs:4-12` — FIFO, non-preemptive, preemptive
- `src/OpdSimulator.Core/Engine/Engine.cs:950-956` — freed server dequeues next patient
- `src/OpdSimulator.Core/Engine/Engine.cs:684-693` — patient records on the result

**Viva explanation:**
- Every external arrival event carries a monotonically increasing `PatientId`. When admitted, `HandleArrival` creates one `Patient` with that ID, its clock arrival time, stage index 0, and its sampled priority, and stores it in the admitted-patient list (`Engine.cs:759-761`).
- If a server is idle the patient starts service immediately; otherwise the patient is appended to stage 0's queue. Whenever a service ends, the freed server immediately dequeues the front patient and starts service, so FIFO service follows queue order (`Engine.cs:747-782,950-956`).
- In FIFO mode, `Queue.Enqueue` always appends to the back and `Dequeue` removes the front (`Queue.cs:35-63`). Every stage arrival also receives a monotonically increasing `StageArrivalOrder`, giving deterministic ordering when priorities tie.
- At the end, `SimulationResult.Patients` contains one `PatientRecord` per generated arrival — admitted or blocked — with ID, priority, arrival, exit, blocked flag, accumulated wait, and interruption count (`Engine.cs:691-693`).

---

## 6. Event Logging and Traceability

**Feature:** Record every simulated event with time, patient, stage, queue lengths, server state, and random-draw information at the configured trace level.

**Code:**
- `src/OpdSimulator.Core/Trace/TraceEvent.cs:31-81` — trace row fields and queue-length conventions
- `src/OpdSimulator.Core/Trace/TraceEventType.cs:13-35` — arrival, start/end service, route, exit, RNG, interrupt
- `src/OpdSimulator.Core/Trace/TraceLevel.cs:16-36` — levels control rendering only
- `src/OpdSimulator.Core/Trace/ITraceSink.cs:13-31` — sink seam (`RecordsEvents`, `RecordsDraws`, `Write`, `Flush`)
- `src/OpdSimulator.Core/Trace/TraceRandomSource.cs:27-63` — passive draw observation
- `src/OpdSimulator.Core/Engine/Engine.cs:765,846,933-942,992-993,1058-1059` — emitted trace rows
- `src/OpdSimulator.Core/Engine/Engine.cs:1076-1135` — trace emission and RNG draw rows
- `src/OpdSimulator.Core/Engine/Engine.cs:466-471` — Serilog debug state snapshot per event

**Viva explanation:**
- Every simulated event can emit a `TraceEvent` with time, type, patient ID, stage name, server ID, queue length, and a details string. Rows exist for arrival, service start, service end, routing, exit, interruption, and random draws (`TraceEvent.cs:31-81`, `Engine.cs:765-1135`).
- The engine writes to an optional `ITraceSink`; the sink decides whether events and draw rows are recorded. `TraceLevel` only changes how the formatter renders rows — it never changes the event stream or the simulation arithmetic (`TraceLevel.cs:7-14`, `ITraceSink.cs:13-31`).
- A `TraceRandomSource` wraps the seeded RNG transparently: it forwards every draw unchanged while counting draws and remembering the latest uniform value; the engine reads those values immediately after each draw to build the RNG row (`TraceRandomSource.cs:49-62`, `Engine.cs:1119-1134`).
- Queue-length conventions are fixed per row type (arrival = queue + 1, start = queue after dequeue, end = queue before refill), and a Serilog debug line records a per-event snapshot of every stage's queue length and server state (`TraceEvent.cs:16-28`, `Engine.cs:466-471`).

---

## 7. Engine Statistics Collection

**Feature:** Track per-stage waiting time, queue length, served counts, per-server utilisation, session totals, not-admitted arrivals, service spans, and patient journey records directly in the engine.

**Code:**
- `src/OpdSimulator.Core/Engine/Engine.cs:458-464` — time-weighted queue area per stage and session
- `src/OpdSimulator.Core/Engine/Engine.cs:523-530` — censored waits for patients still queued at stop
- `src/OpdSimulator.Core/Engine/Engine.cs:539-631` — per-stage metric assembly
- `src/OpdSimulator.Core/Engine/Engine.cs:836-842,895-900` — wait, completed service, and sojourn accumulation
- `src/OpdSimulator.Core/Servers/Server.cs:55-92` — busy time, served count, utilisation bounds
- `src/OpdSimulator.Core/Engine/Engine.cs:639-648,675-721` — session backlog/drain, service intervals, result assembly
- `src/OpdSimulator.Core/Engine/SimulationResult.cs:52-224` — result fields
- `src/OpdSimulator.Core/Engine/StageMetrics.cs:14-174` — per-stage metric fields
- `src/OpdSimulator.Core/Engine/PatientRecord.cs:11-25` — patient record, priority metrics, service interval

**Viva explanation:**
- The engine collects statistics directly as events are processed, not by rebuilding them from a lossy trace: each interval adds `queue.Count × elapsed` to the queue-length area (whole run and per session), and waits are recorded with a timestamp when service starts (`Engine.cs:458-464,841-842`).
- On completion it accumulates sojourn and service totals, closes the open service segment, and records exits; `Server` accumulates busy time across both completed and interrupted segments, increments `PatientsServed` only on true completion, and validates utilisation in `[0, 1]` (`Engine.cs:895-905`, `Server.cs:55-92`).
- At the end it builds one `StageMetrics` per stage with served count, average wait, average stage/service time, queue length, stage and per-server utilisation, throughput, wait samples, queue/busy series, backlog and drain by session, and per-session served/wait/queue figures (`Engine.cs:539-631`).
- Run-level results expose `Intervals` (waiting and service spans), `Patients` journey records, per-priority statistics derived from those records, `NotAdmittedArrivals`, per-session admission counts, and the generated inter-arrival/service samples (`SimulationResult.cs:52-224`, `PatientRecord.cs:11-25`).

---

## 8. Stability Refusal and Bounds

**Feature:** Compute per-stage traffic intensity before running; refuse when any stage is unstable and report every unstable stage with its inputs; assert utilisation stays within valid bounds.

**Code:**
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:239-251` — `RhoFor` per stage
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:270-290` — pre-run validation and unstable collection
- `src/OpdSimulator.Core/Engine/Engine.cs:276-288` — validation runs before seeding
- `src/OpdSimulator.Core/Engine/UnstableSystemException.cs:14-30,42-105` — carries and names every unstable stage
- `src/OpdSimulator.Core/Servers/Server.cs:82-92` — utilisation bounds assertion

**Viva explanation:**
- Traffic intensity is `ρ = λᵢ / (cᵢ·μᵢ)`, where `λᵢ` is the routing-derived (and cap-adjusted) inflow to stage `i`, not just the external rate (`NetworkTopology.cs:244-251`). A single `Validate()` call checks every stage before the run starts.
- If any stage has `ρ ≥ 1`, the engine calls `topology.Validate()` **before** seeding the RNG, so a refused run is refused deterministically and consumes no random draws (`Engine.cs:276-286`).
- The exception message lists every offending stage, not only the first, naming each with its `λ`, server count `c`, `μ`, and `ρ`; when a daily cap was binding it also reports the offered λ before the cap (`UnstableSystemException.cs:58-105`).
- `Server.Utilisation` divides busy time by operating time and throws if the result falls outside `[0, 1]`, turning a bookkeeping mistake into a loud failure instead of a plausible-looking wrong percentage (`Server.cs:82-92`).

---

## 9. Priority Scheduling

**Feature:** FIFO, non-preemptive priority, and preemptive priority per stage; per-class statistics; priority weights normalised when sampling; interrupted work resumes without resampling; equal priority follows original stage arrival order; disabled priority preserves FIFO behaviour and random streams; blocked demand is reflected in admission-cap accounting.

**Code:**
- `src/OpdSimulator.Core/Queues/QueueDiscipline.cs:4-12` — FIFO, non-preemptive, preemptive
- `src/OpdSimulator.Core/Queues/Queue.cs:35-49` — stable priority insertion / FIFO append
- `src/OpdSimulator.Core/Stages/StageSpec.cs:87` — per-stage discipline setting
- `src/OpdSimulator.Core/Engine/Engine.cs:1011-1023` — weighted priority draw
- `src/OpdSimulator.Core/Engine/Engine.cs:1025-1062` — preemption, victim choice, interrupt/resume
- `src/OpdSimulator.Core/Engine/Engine.cs:822-862` — wait accounting and resampling-free resume
- `src/OpdSimulator.Core/Engine/Engine.cs:895-897` — preemptive wait sample at final completion
- `src/OpdSimulator.Core/Engine/Engine.cs:745,753-755,759-761` — priority drawn once; blocked record keeps class
- `src/OpdSimulator.Core/Engine/Engine.cs:985-986` — stage arrival order stamped on route
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:272-276` — weight and discipline validation
- `src/OpdSimulator.Core/Engine/SimulationResult.cs:67-80` — per-class statistics
- `src/OpdSimulator.Core/Engine/PatientRecord.cs:22` — `PriorityMetrics` record
- `src/OpdSimulator.Core/Patients/Patient.cs:31-50` — priority, stage order, remaining work, interruptions

**Viva explanation:**
- Each stage chooses `Fifo`, `NonPreemptive`, or `Preemptive` (`StageSpec.Discipline`, default FIFO). In non-FIFO modes `Queue.Enqueue` inserts by priority ascending (1 = highest) then `StageArrivalOrder` ascending, so higher priority overtakes waiting patients and equal priority stays FIFO — including an interrupted patient returning with its original stage arrival order (`Queue.cs:35-49`, `Patient.cs:31-35`, `Engine.cs:985-986`).
- Priority is sampled at external arrival only when `PriorityWeights` is non-empty: one uniform `U` is multiplied by the sum of weights, then walked down the cumulative weights; weights are validated as one to ten nonnegative finite values with a positive total, so dividing by the sum normalises them implicitly. With empty weights `DrawPriority` returns 1 immediately and consumes no random draw (`Engine.cs:1011-1023`, `NetworkTopology.cs:272-274`).
- Non-preemptive priority lets a higher-priority arrival overtake the queue but never interrupts the patient in service. Preemptive priority calls `TryPreempt`: only a strictly higher priority (smaller number) can interrupt a busy lower-priority patient, only when no server is idle and no completion is due at the same clock instant; the victim is the lowest-priority busy patient, with lowest server ID breaking ties (`Engine.cs:1029-1046`).
- On interruption the victim's remaining work is saved as `endTime − clock`, its completion event is removed from `_activeEnds` so the stale FEL event is ignored later, the busy segment is closed and its busy time counted, and the victim is re-queued. On resume, `StartService` reuses `patient.RemainingService` instead of drawing a new service time, so original sampled work is never re-sampled (`Engine.cs:851-852,1029-1061`, `Server.cs:67-74`).
- Preemptive waits are sampled once at final completion from accumulated `StageWait`; non-preemptive and FIFO waits are recorded at service start (`Engine.cs:841-842,895-897`). Per-class results (`PriorityStatistics`) derive arrivals, completed, blocked, average/max wait, average system time, and interruptions from `PatientRecord`s; blocked arrivals keep their drawn priority, so blocked demand is counted within its class as well as in the admission-cap total (`SimulationResult.cs:70-80`, `Engine.cs:745,753-755`).

---

## 10. Stage Limit and Connected-Network Integrity

**Feature:** Enforce one to three stages across configuration and validation; reject more without silent truncation. Audit that connected stages have a valid external arrival stream and report actual observed stage admissions over operating time separately from expected rates.

**Code:**
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:57-58` — constructor rejects fewer than 1 or more than 3 stages
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:270-290` — topology validation
- `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1454-1468` — user-facing validation "between 1 and 3"
- `src/OpdSimulator.App/Services/SimulationCoordinator.cs:94-95` — run boundary refuses invalid stage count
- `src/OpdSimulator.App/Services/PresetMapping.cs:76-77` — preset with >3 stages rejected without truncating saved data
- `src/OpdSimulator.Core/Engine/Engine.cs:398,761,789-806,947,972-1005` — one external arrival stream and observed stage admissions
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:175-190` — effective (cap-adjusted) and offered expected rates
- `src/OpdSimulator.Core/Engine/StageMetrics.cs:16-20,31-32` — observed vs expected rate fields
- `src/OpdSimulator.Core/Engine/Engine.cs:594-595` — observed arrivals and observed rate computed
- `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs:402-424` — expected, offered, and observed rates reported separately

**Viva explanation:**
- The stage limit is a hard boundary, not a truncation rule: `NetworkTopology` throws if the stage list has fewer than one or more than three entries, the config panel shows "Number of stages must be between 1 and 3", the coordinator refuses invalid counts, and preset loading throws with the saved data preserved rather than dropping stages (`NetworkTopology.cs:57-58`; `ConfigPanelViewModel.cs:1454-1468`; `SimulationCoordinator.cs:94-95`; `PresetMapping.cs:76-77`).
- The network has one connected flow: the engine schedules arrivals only into stage 0 (first at t = 0, then from each stage-0 arrival), and patients reach later stages only through `RouteTo`. Every later stage's inflow is therefore derived from the same external stream routed through earlier stages, not a separate arrival generator (`Engine.cs:398,789-806,947`).
- Each admission increments `_observedArrivals[stageIndex]` — external admissions at stage 0 and routed arrivals inside `RouteTo` — so the engine records the actual observed count for every stage (`Engine.cs:761,986`).
- The reported figures deliberately keep expected and observed flows separate: `ArrivalRate` is the routing-derived, cap-adjusted expected λ; `ObservedArrivalRate` is actual admissions divided by operating minutes; and `OfferedArrivalRate` shows demand before a cap. The calculations text labels all three so a user can audit connected-network behaviour (`StageMetrics.cs:16-20,31-32`, `NetworkTopology.cs:175-190`, `CalculationsTextBuilder.cs:402-424`).

---

## 11. Analytical Boundary Conditions

**Feature:** Ensure the engine records the conditions needed for analytical comparison validity, including scheduling discipline and upstream arrival behaviour.

**Code:**
- `src/OpdSimulator.Core/Engine/SimulationResult.cs:52-67,113` — intervals, topology, seed, patients, priority weights, stage metrics
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:116-148` — arrival rate/distribution, exit stage/probability, stage specs
- `src/OpdSimulator.Core/Stages/NetworkTopology.cs:137-139` — effective arrival distribution (exponential fallback)
- `src/OpdSimulator.Core/Stages/StageSpec.cs:87-121` — queue discipline and effective service distribution
- `src/OpdSimulator.Core/Engine/StageMetrics.cs:16-41` — observed vs expected flow and ρ on each stage
- `src/OpdSimulator.Core/Engine/Engine.cs:684-706` — result fields populated from the actual run
- `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:233-328` — applicability checks and refusals

**Viva explanation:**
- The finished `SimulationResult` carries the exact `Topology` used, the `Seed`, priority weights, patient records, and per-stage metrics, so an analytical comparison reads the configuration the run actually executed rather than reconstructing defaults elsewhere (`SimulationResult.cs:52-67,113`; `Engine.cs:684-706`).
- Each `StageSpec` exposes its scheduling discipline and effective service distribution (exponential with mean `1/μ` when only a rate is supplied), and the topology exposes the configured arrival distribution, falling back to exponential with mean `1/λ₀`, plus the exit stage and probability (`StageSpec.cs:87-121`, `NetworkTopology.cs:127-148`).
- Each `StageMetrics` entry separates expected routing-derived `ArrivalRate`/`Rho` from `ObservedArrivals`/`ObservedArrivalRate` measured over operating time, so theory can be compared with the configured model while the user can see whether the simulated flow matched it (`StageMetrics.cs:16-41`, `Engine.cs:593-600`).
- The shared applicability contract refuses a comparison when its assumptions fail: steady-state horizon too short, priority scheduling on a non-FIFO stage, calendar admission/drain or a daily cap in the run, or non-exponential arrivals/service where M/M/c or M/G/c assumes them — each refusal names the offending condition (`AnalyticalValidationService.cs:233-328`).

---

## 12. Reproducibility and Fairness Checks

**Feature:** Deterministic output for a fixed seed; no hidden global random state; new features that are disabled must not consume random draws or alter prior results.

**Code:**
- `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:12-35` — one seeded `System.Random`, default seed 42
- `src/OpdSimulator.Core/Engine/Engine.cs:284-288` — seed reset at the start of every run
- `src/OpdSimulator.Core/Engine/Engine.cs:343-352` — fresh per-run state reset
- `src/OpdSimulator.Core/Trace/TraceRandomSource.cs:27-63` — transparent draw observation
- `src/OpdSimulator.Core/Distributions/MathNetRandomAdapter.cs:32-107` — MathNet randomness forwarded to the same source
- `src/OpdSimulator.Core/Engine/Engine.cs:320-341` — samplers built without drawing
- `src/OpdSimulator.Core/Engine/Engine.cs:851-856` — resume uses stored work; draw only for new service
- `src/OpdSimulator.Core/Engine/Engine.cs:1011-1014` — no priority draw when disabled
- `src/OpdSimulator.Core/Servers/RandomIdleSelection.cs:30-37` — single idle server skips draw
- `src/OpdSimulator.Core/Engine/Engine.cs:1131-1135` — RNG row only when a draw occurred

**Viva explanation:**
- All randomness enters through one injected `IRandomSource`. `SeededRandomSource` is the only place in Core that constructs `System.Random`, with default seed 42; at the start of every run the engine resets per-run state and calls `_random.SetSeed(seed)`, so the same seed and configuration reproduce the same draw sequence, event order, and results (`SeededRandomSource.cs:12-35`, `Engine.cs:284-288,343-352`).
- `TraceRandomSource` is a passive wrapper that forwards `NextDouble` unchanged while recording the count and latest value; attaching tracing never changes results (`TraceRandomSource.cs:49-62`). Non-exponential families go through `MathNetRandomAdapter`, which forwards `Random` methods to the same `IRandomSource` rather than a hidden MathNet generator (`MathNetRandomAdapter.cs:32-107`).
- Building per-stage samplers consumes no draws, and disabled or not-needed features skip draws entirely: empty `PriorityWeights` returns priority 1 without a draw, resuming a preempted patient reuses `RemainingService` without re-sampling, and selecting the only idle server requires no uniform draw (`Engine.cs:320-341,851-852,1011-1014`; `RandomIdleSelection.cs:30-37`).
- An RNG row is emitted only when a draw actually happened (`EmitRngDrawIfDrawn` checks `DrawCount` changed), so trace draw numbering matches the random stream and turning a feature off leaves the previous run's sequence untouched (`Engine.cs:1131-1135`).

---

## Coverage note

All twelve feature rows of §5.2 in `AI_ASSISTANCE_AND_PROMPT_RECORD.md` map one-to-one onto the twelve sections above. The eleven requirement bullets of §5.1 are also all covered: its discrete-event bullet is split into engine foundation (§1) and admission/FIFO flow (§5), and stability (§8) covers both the pre-run refusal and the utilisation bounds check.
