# Section 8 — Control Flow and Concurrency

The system has one algorithmic control flow (the discrete-event loop) and one
UI concurrency model (worker + dispatcher). Neither uses locks, and no
background task is cancellable; correctness under overlap is achieved by
generation counters. This section documents both, and names the places where
that choice has consequences.

## 8.1 The engine loop

`Engine.RunCore` is the only event loop (`src/OpdSimulator.Core/Engine/Engine.cs:244`).
Its shape, with line citations:

```mermaid
flowchart TD
    A["RunCore entry<br/>src/OpdSimulator.Core/Engine/Engine.cs:244"] --> B["topology.Validate()<br/>:257"]
    B -->|unstable| X["UnstableSystemException<br/>:257"]
    B --> C["_random.SetSeed(seed)<br/>:263"]
    C --> D["build stages + per-stage samplers<br/>:284-318"]
    D --> E["fel.Enqueue(Arrival at t=0)<br/>:361"]
    E --> F{"fel.Count > 0"}
    F -- no --> Z["collect StageMetrics<br/>:466"]
    F -- yes --> G["evt = fel.Dequeue(); clock = evt.Time<br/>:371-372"]
    G --> H["gate.AdvanceTo(clock)<br/>:384"]
    H --> I["backlog capture at session close<br/>:391-412"]
    I --> J["time-weighted queue area + sample<br/>:416-425"]
    J --> K{"evt.Type"}
    K -->|Arrival| L["HandleArrival<br/>:622"]
    K -->|*End| M["HandleServiceEnd<br/>:761"]
    L --> N["schedule next arrival<br/>:701-718"]
    M --> O["StartService next / route<br/>:721 / :899"]
    N --> P{"completion cap reached?<br/>:455"}
    O --> P
    P -- no --> F
    P -- yes --> Z
```

Five properties of that loop matter for reasoning about the program:

1. **The clock only ever moves forward.** `clock = evt.Time` (`:371`) takes the
   next event's timestamp; there is no separate clock increment. An event that
   schedules something in the past is impossible because every sampler returns
   a positive duration (`StartService` `:751`, `HandleArrival` `:701`).
2. **The simulator does not sleep.** All time is data. A 10,000-minute run
   completes in wall-clock milliseconds, which is why the UI can run several
   in a session.
3. **The FEL is the only scheduling surface.** Both `Arrival` and the three
   completion types are enqueued there; nothing is called recursively except
   `StartService`, which is a direct hand-off when a server is idle.
4. **State is per run.** Queues and servers are rebuilt from the topology at
   `:284-287`; no queue survives between runs. The comment at `:277-278`
   states that this is deliberate.
5. **The engine is single-threaded.** There is no `lock`, `Interlocked` or
   concurrent collection in Core. A run owns its engine instance and its
   random source.

### Why the stability check precedes seeding

`topology.Validate()` runs before `_random.SetSeed(seed)` (`:257`, `:263`).
The comment at `:254-256` gives the reason: a refused configuration must not
consume random draws, so the same seed still produces the same sequence when
the user fixes the configuration and reruns.

## 8.2 Determinism

Determinism is a testability contract, and the code enforces it at four
points:

| Mechanism | Where | Effect |
|---|---|---|
| Event ordering `(time, type, sequence)` | `src/OpdSimulator.Core/Events/Event.cs:15`; `EventType` values `:9-23` | Equal-time events have a fixed order |
| Seeded source | `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:12` | Same seed → same draws |
| Seed after validation | `src/OpdSimulator.Core/Engine/Engine.cs:257`, `:263` | A refusal consumes nothing |
| Draw-order stability | `src/OpdSimulator.Core/Engine/Engine.cs:294-306` | The exponential path is bit-identical to the legacy sampler |

The last point is why the regression (seed 42 → 29,892 served, mean wait
0.724) can be asserted at all; the remark at `:138-140` names it. Any change
that consumes an extra draw for an exponential stage breaks that guard, and
the code says so.

The trace wrapper `TraceRandomSource` observes draws without consuming them
(`src/OpdSimulator.Core/Trace/TraceRandomSource.cs:27`), so turning tracing on
does not change the arithmetic.

## 8.3 The calendar gate

`CalendarGate` is a nested private class (`src/OpdSimulator.Core/Engine/Engine.cs:1018`)
because it needs the engine's clock and stage count but is not public API.
It owns the session bookkeeping:

| Responsibility | Line |
|---|---|
| Resolve the nth-open-day list | `:1050` (`calendar.EnumerateSessions`) |
| Stop time = end of last session's window | `:1058` |
| Per-session admitted/screening-admitted counters | `:1060-1064`, `:1105`, `:1111` |
| Attribute draining work to the session that produced it | `:1089-1093` |
| Cap screening-bound arrivals only | `:1111`, `:1199-1204` |

The admission decision itself is in `HandleArrival`:

```text
inWindow  = gate is null || gate.IsInWindow(clock)          // :644
bypassed  = draw at arrival when topology.BypassAtArrival    // :651-660
admitted  = inWindow && gate.TryAdmit(clock, screeningBound) // :667
if (!admitted) gate.NoteNotAdmitted()                        // :672
```

Two rules are explicit in the code and easy to get wrong:

- **Window first, routing second.** The comment at `:636-642` states that a
  patient who cannot be admitted never reaches a routing draw. That keeps the
  RNG stream independent of opening hours.
- **The daily cap counts Screening-bound admissions only.** A bypassed
  patient does not consume a place (`:666`, and the gate's own doc at
  `:1046`). "Admitted" in the results still counts every arrival, which
  is a different counter (`:1099-1105`) — deliberately, so enabling the cap
  cannot silently change what the word means.

## 8.4 Routing

`RouteTo` (`:899`) is the only place a patient changes stage. It applies, in
order: exit probability, bypass (when not handled at arrival), then the next
stage. The routing probabilities and indices are computed in
`NetworkTopology` (`src/OpdSimulator.Core/Stages/NetworkTopology.cs:309`,
`:323`) and carried as integers into the engine. The engine never sees a stage
name, which is why the same loop runs a 2-stage and a 3-stage network.

When bypass is configured at the front door (`BypassAtArrival`), the draw
happens in `HandleArrival` (`:651-660`) rather than in `RouteTo`; the comment
at `:646-650` explains that firing the coin at the skipped stage instead would
double-count a 3-stage chain.

## 8.5 UI concurrency

The UI is a single-threaded Avalonia dispatcher. Long work is moved off it in
exactly six places, all following the same shape:

| Work | Worker | Marshals back via | Stale-result guard |
|---|---|---|---|
| Auto-fit on load | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:238` | `Dispatcher.UIThread.Post` `:252` | `_autoFitGeneration` `:196`, `:254-259` |
| Simulation run | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:434` | `:454` | `StartRun` reset; one run per Start |
| Steady-state validation | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:564` | `await` on UI context | awaited, no overlap guard |
| Input analysis charts | `src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs:70` | `:73` | `_generation` `:51`, `:75-82` |
| Output verification | `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs:104` | `:107` | `_generation` `:77`, `:109-116` |
| Analytical validation | `src/OpdSimulator.App/ViewModels/AnalyticalValidationViewModel.cs:176` | `:179` | `_generation` `:108`, `:181` |

### The run path

`MainViewModel.OnRunRequested` (`:418`) validates the parameters, calls
`Results.StartRun()` (`:431`), then starts `Task.Run` (`:434`). Status text is
posted per callback:

```csharp
status => Dispatcher.UIThread.Post(() => Results.StatusText = status)
```

(`:440`). Completion posts a single lambda that calls `Results.CompleteRun`,
`ApplyVerification` and `ApplyAnalyticalValidation` (`:454-458`). Because all
three touch `ObservableCollection` instances, they must run on the UI thread;
that is the reason for the `Post`, not a stylistic preference.

### Why generation counters instead of cancellation

None of the five workers takes a `CancellationToken`. Instead each increments
an integer before starting and compares it after the work completes; a
mismatch drops the result.

- Auto-fit: `_autoFitGeneration` (`src/OpdSimulator.App/ViewModels/MainViewModel.cs:196`). The check is at
  `:254-259`, with a warning that names the superseded file (`:262-263`).
- Input analysis: `_generation` (`src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs:51`), checked at
  `:75`.
- Verification: `_generation` (`src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs:77`),
  checked at `:109`.

The consequence is that superseded work still runs to completion and is then
discarded. That is acceptable because each pass is bounded by file size and
the results are pure; it would not be acceptable for an unbounded stream.

### No shared mutable state across threads

The workers receive immutable or locally owned inputs:

- the coordinator gets a `SimulationParameters` record and a
  `DataBindingResult` (read-only collections);
- `AutoFitService.Fit` gets the binding and α;
- the chart services get plain records.

The only cross-thread mutation is the posted UI update. There is no `lock` in
the App project (`grep -rn 'lock (' src/OpdSimulator.App` returns nothing),
which is consistent with this design rather than an omission.

### `async void`

There are five `async void` handlers, and each is an event handler where the
pattern is required by the delegate signature:

- `MainViewModel.OnUploadRequested` (`:355`)
- `MainViewModel.OnSteadyStateValidationRequested` (`:587`)
- `Views/ResultsPanel.OnCalculationsRequested` (`:50`)
- `Views/ConfigPanel.OnClearAllRequested` (`:85`)
- `Views/ControlsDemo.OnOpenDialogClick` (`:37`)

The comment at `src/OpdSimulator.App/ViewModels/MainViewModel.cs:582-586` states the rule: an `async void`
handler is correct only at an event boundary, and the method must catch its
own failures. The dialog handlers await `ShowDialog` and do not let an
exception escape.

## 8.6 CLI control flow

The CLI is synchronous. `Program.Main` calls `Run`, which calls exactly one
command, which returns an `int`. There is no worker thread and no dispatcher.
The only asynchronous-looking construct is the `using var fileLogger`, which
flushes on dispose (`src/OpdSimulator.Cli/Program.cs:54`).

Consequences:

- a CLI run cannot be cancelled except by killing the process;
- `trace` streams to stdout while the run proceeds, because
  `TextWriterTraceSink` writes immediately (`src/OpdSimulator.Core/Trace/TextWriterTraceSink.cs:14`);
- the console sink is filtered to `Information` so trace lines are the only
  stdout content (`src/OpdSimulator.Cli/Program.cs:199-209`).

## 8.7 Control-flow invariants

These are the properties a reviewer should check after any change:

1. **One event, one clock assignment.** `clock` is set only at `:371`.
2. **No draw before validation.** `topology.Validate()` precedes
   `SetSeed` (`:250`, `:257`).
3. **No UI mutation off the dispatcher.** Every `ObservableCollection` write
   is reachable only from a `Dispatcher.UIThread.Post`, an awaited UI-context
   continuation, or a synchronous UI-thread method.
4. **A superseded background result is dropped, not applied.** Every worker
   with an overlap window has a generation check.
5. **No lock is needed because nothing is shared.** If a future change shares
   a collection between a worker and the UI, this section's claim becomes
   false and the change must add synchronisation.
