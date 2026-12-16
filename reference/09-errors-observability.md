# Section 10 — Errors and Observability

The program has three observability surfaces — logs, a crash file, and the
event trace — and three error surfaces — dialogs, banners/inline errors, and
process exit codes. They are layered so that a user never sees a stack trace
and an operator can always find one.

## 10.1 Exception taxonomy

| Exception | Thrown by | Meaning | Reaches the user as |
|---|---|---|---|
| `UnstableSystemException` | `NetworkTopology.Validate` (`src/OpdSimulator.Core/Stages/NetworkTopology.cs:448`), called at `src/OpdSimulator.Core/Engine/Engine.cs:257` | Some stage has ρ ≥ 1 | A refusal banner with every stage listed (`src/OpdSimulator.App/Services/SimulationCoordinator.cs:229-232`) |
| `ArgumentOutOfRangeException` (`exitProbability`) | `NetworkTopology` constructor | p_exit outside `[0,1)` | Refusal banner (`src/OpdSimulator.App/Services/SimulationCoordinator.cs:234-238`) |
| `DataValidationException` | `DataValidator.Validate` (`src/OpdSimulator.Data/Validation/DataValidator.cs:188`) | A file failed validation | The non-throwing API is used by both front ends; the exception is for callers that want to abort |
| `InvalidOperationException` | `Engine` (no config; unknown event type) | Internal misuse | App: logged Error and turned into a clean banner (`src/OpdSimulator.App/ViewModels/MainViewModel.cs:443-449`); CLI: Fatal + exit 3 |
| `ArgumentException` | `SimulationCoordinator.RequirePerStageList` (`:362`) | Parameter lists out of sync | Defect surfaced loudly; not a user-input error |

There is no custom exception for "user typed a bad number". Validation
failures are field state (`ConfigFieldViewModel.HasError`), not exceptions.
The only custom exceptions in the repository are the two above plus
`DataValidationException` (`src/OpdSimulator.Core/Engine/UnstableSystemException.cs:40`,
`src/OpdSimulator.Data/Validation/DataValidationException.cs:11`).

## 10.2 The rule at each boundary

| Boundary | Rule | Evidence |
|---|---|---|
| Engine | Refuse before drawing; throw a typed exception | `src/OpdSimulator.Core/Engine/Engine.cs:257-263` |
| Coordinator | Convert known exceptions to `RunOutcome.Error`; never throw at the UI | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:229-238` |
| View model | Catch the unexpected, log Error, show a clean banner | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:434-461` |
| View | Dialog handlers await the modal inline; the one handler that awaits a background run catches, logs, and resets its flag | `src/OpdSimulator.App/Views/ResultsPanel.axaml.cs:50-73`; `src/OpdSimulator.App/ViewModels/MainViewModel.cs:587-601` |
| CLI command | Invalid input → exit 2; refused run → exit 1; unexpected → exit 3 | `src/OpdSimulator.Cli/Program.cs:60-64`, commands |
| AppDomain / Task / Dispatcher | Last-resort report to crash log + dialog | `src/OpdSimulator.App/App.axaml.cs:27-65` |

The coordinator's conversion is the load-bearing one: it means a simulation
failure is data, not control flow. `RunOutcome.Error` is null only on success
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:22-33`).

## 10.3 Crash reporting

`CrashReporter` is `internal static` (`src/OpdSimulator.App/Services/CrashReporter.cs:16`).
`Report` does two things: writes the file, then posts a dialog to the UI
thread (`:27-53`).

### File

`logs/crash-YYYYMMDD.log`, relative to `Environment.CurrentDirectory`
(`:86-89`). Each report is **appended**, never truncated (`:101`), so a
sequence of crashes is preserved.

The record contains (`:92-99`):

- a header with source and local timestamp;
- application version;
- full command line;
- OS and .NET version;
- simulation state (default `"N/A (no active simulation)"`, `:27`);
- the full exception with stack trace;
- a 72-character separator.

Two observations against the documented crash-log format:

1. The timestamp is `yyyy-MM-dd HH:mm:ss (local)`, not ISO 8601 with offset.
2. `simulationState` is never populated by the run coordinator; the only
   default is used, so a simulation crash does not record the last event,
   clock or patient.

Both are visible in the code at `:27` and `:93`. They are gaps between the
intent stated in the type summary and the implementation, not undocumented
behaviour.

### Dialog

`BuildDialog` (`:117`) constructs a plain `Window` at 640×260, non-resizable,
with the exception message and the log path (`:121-128`). It is not a
`ThemedDialog`; it is deliberately minimal because it may run when the theme
or the main window is already failing. If showing the dialog itself throws,
the empty catch at `:47-51` swallows it with a comment: the log has already
been written. This is the only empty catch in the App project.

### The three hooks

| Hook | Installed | Behaviour |
|---|---|---|
| `AppDomain.CurrentDomain.UnhandledException` | `src/OpdSimulator.App/App.axaml.cs:27` | Report as `AppDomain` |
| `TaskScheduler.UnobservedTaskException` | `:33` | Wayland quirk → Information; otherwise Report and `SetObserved` |
| `Dispatcher.UIThread.UnhandledException` | `:60` | Report and set `Handled = true` |

`IsIgnorableWaylandQuirk` (`src/OpdSimulator.App/Services/CrashReporter.cs:63`) walks the inner-exception
chain and matches both the message and the type name, because the DBus error
class varies by `Tmds.DBus` version (`:69-75`).

## 10.4 Logging

### App

`Program.ConfigureLogging` (`src/OpdSimulator.App/Program.cs:47-67`) builds one
Serilog logger with:

| Sink | Path | Minimum level |
|---|---|---|
| Console | stdout | Debug (global) |
| Rolling file | `logs/app-.log` | Debug, 7 files retained, shared |
| Error file | `logs/errors-.log` | Warning, 7 files retained |

The log directory is `Path.Combine(Environment.CurrentDirectory, "logs")`
(`:49`), created if absent (`:50`). `Log.CloseAndFlush()` runs in a `finally`
around the desktop lifetime (`:26-29`), so buffered records survive an
exception out of the UI loop.

### CLI

`CreateMainLogger` (`src/OpdSimulator.Cli/Program.cs:199-209`) is the same
three-sink shape with `logs/app-.log` and `logs/errors-.log`.
`CreateFileOnlyLogger` (`:211-220`) drops the console sink and is handed to
commands, so a refusal prints one clean line to stderr while its stack trace
lands only in the file. The comment at `:52-54` states this as the intent.

The CLI's console sink is restricted to `Information`, and the invocation is
logged at `Debug` (`:91-93`). That is what keeps `trace` stdout free of
logger noise.

### What is logged where

| Level | Used for | Example |
|---|---|---|
| `Verbose` | Not used in the inspected paths | — |
| `Debug` | Every event, queue length, draw | `src/OpdSimulator.Core/Engine/Engine.cs:427`, `:755` |
| `Information` | Run start/end, app start/exit, accent pin | `src/OpdSimulator.Core/Engine/Engine.cs:268`, `src/OpdSimulator.App/App.axaml.cs:141` |
| `Warning` | Recoverable: superseded fit, refused run, parse fallback | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:256`, `src/OpdSimulator.App/Services/SimulationCoordinator.cs:230` |
| `Error` | Unexpected failure, misconfigured parameter lists | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:447`, `src/OpdSimulator.App/Services/SimulationCoordinator.cs:367` |
| `Fatal` | CLI unexpected failure | `src/OpdSimulator.Cli/Program.cs:62` |

Engine events at `Debug` are the per-event stream. A 10,000-minute run can
produce a very large `app-.log`; the rolling limit caps the number of files,
not their size. This is why the GUI's trace is kept separately and bounded
(§10.5).

## 10.5 The event trace

The trace is the viva-facing observability surface. It is separate from
Serilog by design:

| Component | Role | Citation |
|---|---|---|
| `TraceEvent` | One row: type, time, patient, stage, server, queue, details | `src/OpdSimulator.Core/Trace/TraceEvent.cs:31` |
| `TraceEventType` | Arrival, StartService, EndService, Route, Exit, Rng | `src/OpdSimulator.Core/Trace/TraceEventType.cs:13-31` |
| `TraceLevel` | Minimal / Standard / Detailed / Debug | `src/OpdSimulator.Core/Trace/TraceLevel.cs:16` |
| `TraceFormatter` | Applies the level; drops Rng below Debug | `src/OpdSimulator.Core/Trace/TraceFormatter.cs:57-75` |
| `ITraceSink` | Receives events | `src/OpdSimulator.Core/Trace/ITraceSink.cs:13` |
| `TextWriterTraceSink` | CLI streaming | `src/OpdSimulator.Core/Trace/TextWriterTraceSink.cs:14` |
| `NullTraceSink` | Discards | `src/OpdSimulator.Core/Trace/NullTraceSink.cs:11` |
| `CollectionTraceSink` | GUI bounded buffer, capacity 50,000 | `src/OpdSimulator.App/Services/CollectionTraceSink.cs:19` |

The level filters **rendering only**; the engine emits the same event
sequence at every level (`src/OpdSimulator.Core/Trace/TraceLevel.cs:6-16`). `CollectionTraceSink` drops
the oldest lines past capacity (`:19`, `:61-65`), so a long run cannot exhaust
memory.

## 10.6 User-facing error surfaces

### Banners

`ErrorBanner` renders a severity-coloured message (`src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs:28`);
`BannerSeverity` selects the accent (`:9`). The results panel binds
`RunError` and shows the banner only when `HasError` is true
(`src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:835`, `src/OpdSimulator.App/Views/ResultsPanel.axaml:118-124`).

### Inline field errors

`ValidatedField` owns the error zone (`src/OpdSimulator.App/Controls/ValidatedField.axaml:56-72`).
Validation is blur-based; `ConfigFieldViewModel` clears the error as soon as
the value changes (`src/OpdSimulator.App/ViewModels/ConfigFieldViewModel.cs:32-35`). The Start
gate names every missing field rather than a generic "invalid"
(`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2840-2911`).

### Disabled Start

When Start is disabled, the reason is a tooltip/banner, not silence. The
blocked message is assembled from visible-and-in-use fields plus the
mode-specific missing values (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2840-2911`), and
`IsAutoFitting` adds the "fitting the uploaded data" reason (`:2885-2888`).

## 10.7 Exit codes

| Code | Meaning | Source |
|---|---|---|
| 0 | Success | Each command returns 0 |
| 1 | Refused: unstable system, ρ ≥ 1, or data validation failed | `src/OpdSimulator.Cli/Program.cs:19-20`; `src/OpdSimulator.Cli/Commands/CliShared.cs:19-44` |
| 2 | Invalid command-line usage | `src/OpdSimulator.Cli/Program.cs:82-86`, `:109-114`, each command's `Fail` |
| 3 | Unexpected exception (defect) | `src/OpdSimulator.Cli/Program.cs:60-64` |

Code 3 is not part of the documented three-code contract; it exists so a
defect is distinguishable from a refusal. The `validate` verb is handled by
the switch but missing from `GlobalUsage` (`:29-41` vs `:95-106`).

## 10.8 Observability gaps visible in the code

These are facts, not requests:

1. **The GUI does not log a run's parameters at Information.** The engine
   logs stage names, λ, seed and ρs (`src/OpdSimulator.Core/Engine/Engine.cs:268-275`), but the chosen
   distribution families and the fitted μ values are not in that line.
2. **`simulationState` in a crash report is always the default.** Nothing
   calls `CrashReporter.Report` with a populated state.
3. **`Verbose` is unused.** No `_log.Verbose` call was found in Core.
4. **The rolling file has a count limit, not a size limit**
   (`src/OpdSimulator.App/Program.cs:55-59`). A single very long run can create a large file.
