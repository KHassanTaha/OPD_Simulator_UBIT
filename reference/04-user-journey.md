# Section 5 — User Journey

This section follows the two supported configuration paths through the UI and
the CLI. Path A is "fit from data"; Path B is "enter manually". Both converge on
the same `SimulationParameters` record and the same coordinator
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:91`). The split is
explicit in the code: `DataSourceMode` has exactly two members
(`src/OpdSimulator.App/Models/DataSourceMode.cs:8-14`), and the config panel
switches on it for visibility and gating
(`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:192-195`).

## 5.1 What the user can actually see

The window has three tabs, not four:

| Tab | Index | Content | Evidence |
|---|---|---|---|
| Simulation | 0 | config panel (left) + results panel (right) | `src/OpdSimulator.App/Views/MainWindow.axaml:61-84` |
| Input | 1 | upload, preview, historical metrics, observation window, fit analysis | `src/OpdSimulator.App/Views/MainWindow.axaml:86-91` |
| Help | 2 | placeholder card, not a rendered manual | `src/OpdSimulator.App/Views/MainWindow.axaml:93-99` |

The file comment states that the Token Generator tab was removed and that
`FR-TOKEN` remains planned work (`src/OpdSimulator.App/Views/MainWindow.axaml:27-31`).
Any statement that the shipped UI has a token tab is contradicted by the XAML.

The Help tab renders `PlaceholderContent` with the text "In-program guide
rendered from the embedded user manual with a searchable section list — Phase 6."
(`src/OpdSimulator.App/Views/MainWindow.axaml:96-97`). The manual *is* embedded as
an assembly resource at build time
(`src/OpdSimulator.App/OpdSimulator.App.csproj:37-39`), but no view code reads
that resource: the tab is still the placeholder. `PlaceholderContent` exists
precisely as "interim shell filler"
(`src/OpdSimulator.App/Controls/PlaceholderContent.axaml.cs:11-44`).

## 5.2 Path A — fit from an uploaded data file

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant V as MainWindow<br/>src/OpdSimulator.App/Views/MainWindow.axaml.cs
    participant M as MainViewModel
    participant C as ConfigPanelViewModel
    participant A as DataAnalyzer
    participant D as Data loaders + validator
    participant I as InputTabViewModel
    participant R as ResultsPanelViewModel

    U->>V: click "Upload Data"<br/>src/OpdSimulator.App/Views/InputTab.axaml:21 (or config upload)
    V->>M: PickDataFileAsync()<br/>src/OpdSimulator.App/Views/MainWindow.axaml.cs:36-57
    M->>M: Config.ApplyLoadedFile(path)<br/>src/OpdSimulator.App/ViewModels/MainViewModel.cs:375
    M->>C: ApplyLoadedFile(path)<br/>src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1452
    C->>A: DataAnalyzer.Analyze(path)<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:22
    A->>D: DataLoaderFactory.Create + Load<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:35-36
    A->>D: DataValidator.ValidateReturningIssues<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:47
    A->>A: inter-arrival gaps within session<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:82-83
    A->>A: stage detection + per-stage μ<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:110-122
    A->>A: p_exit + p_bypass<br/>src/OpdSimulator.App/Services/DataAnalyzer.cs:131-141
    A-->>C: DataBindingResult
    C->>C: adopt stages, apply fitted routing,<br/>recompute gate<br/>src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1475-1498
    C-->>M: DataBindingChanged event<br/>src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1444
    M->>I: SetLoadedFile(binding)<br/>src/OpdSimulator.App/ViewModels/MainViewModel.cs:203-206
    M->>M: StartAutoFitPass() (background)<br/>src/OpdSimulator.App/ViewModels/MainViewModel.cs:225
    M->>R: (indirect) results unchanged until Start
```

Key behaviours in that flow, all traceable to code:

1. **One picker, one load path.** Both the config panel's upload and the Input
   tab's upload raise an event that `MainViewModel` handles by calling
   `PickAndLoadDataFileAsync` (`src/OpdSimulator.App/ViewModels/MainViewModel.cs:141-143`,
   `:363-383`). The picker itself filters to `*.xlsx` and `*.csv`
   (`src/OpdSimulator.App/Views/MainWindow.axaml.cs:44-47`).
2. **Analysis never throws at the user.** `DataAnalyzer.Analyze` returns a
   `DataBindingResult` with an `ErrorMessage` for a missing file (`:24-30`) and
   for a parse failure (`:38-45`). Validation issues are carried as a list rather
   than thrown (`:47`).
3. **λ has two estimates.** MLE is `1 / mean(within-session gap)`
   (`src/OpdSimulator.App/Services/DataAnalyzer.cs:82-83`); the window estimate
   is `arrivals / operating minutes`
   (`src/OpdSimulator.App/Services/DataAnalyzer.cs:106-108`). Gaps that cross a
   session boundary are excluded from the MLE sample by
   `ComputeWithinSessionGaps` (`:186-200`), whose remark explains that an
   overnight closure is not an inter-arrival time (`:171-184`).
4. **The file's stage list is adopted only while the list is still the data's
   own.** `AdoptStagesFromDataIfDefault` returns early once provenance is
   `UserSet` (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1506-1524`).
5. **A stage-count mismatch is surfaced, not silently reconciled.**
   `RecomputeStagesMismatch` builds a message for "data has fewer" and "data has
   more" and marks each uncovered row with `DataCoverageWarning`
   (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1542-1585`). The user
   resolves it with "Sync stages from data" or "Keep current stages"
   (`src/OpdSimulator.App/Views/InputTab.axaml:68-77`).
6. **An automatic fit pass runs in the background** and writes the winning
   families back into the rows. A generation counter prevents an older file's
   report from overwriting a newer one
   (`src/OpdSimulator.App/ViewModels/MainViewModel.cs:196`, `:234-259`).

### The Input tab after a load

The Input tab is the only home for data-side content. It shows, in order: the
upload/clear buttons and status (`src/OpdSimulator.App/Views/InputTab.axaml:21-30`),
the data preview (`:48`), the stage-mismatch banner (`:68`), the "Use for
simulation →" action (`:86`), recorded server counts and historical utilisation
(`:105-181`), the observation-window selector (`:194-212`), the two λ estimates
and the "Use for this run" radios (`:230-251`), and the distribution-fit cards
(`:261-286`).

"Use for simulation →" does three things and then switches tabs
(`src/OpdSimulator.App/ViewModels/MainViewModel.cs:332-347`):

1. sets `SourceMode = FitFromData`;
2. copies the recorded historical server counts into the Stages rows exactly
   once, then acknowledges them so a later visit cannot overwrite hand tuning
   (`:340-344`, and `SeedServerCountsFromHistory` at
   `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1650-1705`);
3. selects tab index 0.

## 5.3 Path B — enter parameters manually

```mermaid
stateDiagram-v2
    [*] --> Empty: launch (no auto-restore)
    Empty --> ManualEditing: source = Enter parameters manually
    Empty --> FitMode: source = Fit from an uploaded data file
    FitMode --> FileLoaded: upload valid file
    FileLoaded --> FitMode: clear file
    ManualEditing --> GateOpen: λ > 0, every μ > 0,<br/>servers ≥ 1, p_exit in [0,1)
    GateOpen --> Running: Start Calculation
    Running --> Results: outcome.Result != null
    Running --> Refused: outcome.Result == null
    Refused --> ManualEditing: fix fields
    Results --> Running: Start Calculation again
    Results --> Empty: Clear All (confirmed)
    ManualEditing --> Empty: Clear All (confirmed)
    FileLoaded --> Empty: Clear All (confirmed)
```

The manual path's field set is the same `ConfigFieldViewModel` instances the data
path writes into, so switching source does not duplicate state. What changes is
which fields are *visible and gated*:

- The comma-list μ field is visible only in fit mode
  (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:195`).
- The data-source strip is visible only in fit mode (`:192`).
- p_exit and p_bypass are visible only with at least two stages (`:660`, `:669`).
- The daily cap is visible only in the two calendar modes (`:680`).

The Start gate is a completeness check, not a try-then-banner check. It is
recomputed by `RecomputeBlockingState`, which collects the fields that are both
visible and in use, adds the mode-specific missing values, and writes a
human-readable `StartBlockedMessage` naming what is missing
(`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2840-2911`). The
command's `CanExecute` reads `StartIsEnabled` (`:1217`), and the button is bound
to `PrimaryText="Start Calculation"` on a pinned footer
(`src/OpdSimulator.App/Views/ConfigPanel.axaml:439`).

The gate also refuses while an auto-fit is in flight: `IsAutoFitting` adds
"fitting the uploaded data (this finishes on its own)" to the blocked message
(`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2885-2888`).

## 5.4 Running and reading the results

`StartCalculation` raises `RunRequested` (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:153-154`).
`MainViewModel.OnRunRequested` then:

1. builds `SimulationParameters` via `TryBuildRunParameters`; if it is null it
   refuses with a banner instead of starting
   (`src/OpdSimulator.App/ViewModels/MainViewModel.cs:418-429`);
2. calls `Results.StartRun()` and sets the χ² α
   (`:431-432`);
3. runs `SimulationCoordinator.Run` on a `Task.Run` worker, marshalling status
   text through `Dispatcher.UIThread.Post` (`:434-461`);
4. on completion posts `Results.CompleteRun(...)`, then populates the two
   validation widgets (`:456-458`).

The results panel's widgets are user-selectable, and the selector lists seven:
Metrics, Chi-square, Utilisation, Queue length, Wait histogram, Simulation
verification, Analytical validation
(`src/OpdSimulator.App/Views/ResultsPanel.axaml:97-103`). The event trace is *not*
in that list; `WidgetPreferences` explains that the trace is pinned and an old
`"trace"` key is read and ignored
(`src/OpdSimulator.App/Services/WidgetPreferences.cs:40-46`).

The panel renders, in order: run summary and effective routing
(`src/OpdSimulator.App/Views/ResultsPanel.axaml:57-69`), status and error banner
(`:118-124`), performance measures with system totals and a per-stage table
(`:132-220`), backlog/drain (`:230-254`), stability (`:270-282`), per-session
totals (`:305-335`), per-server utilisation (`:345-367`), charts (`:379-470`),
statistical validation (`:481-573`), and the pinned trace.

## 5.5 Clear All

"Clear All" is a destructive action and is confirmed by a themed dialog before
anything is cleared. The command only raises `ClearAllRequested`
(`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:161-162`); the view
confirms, then calls `MainViewModel.ResetAll`
(`src/OpdSimulator.App/ViewModels/MainViewModel.cs:392-399`). That method resets
the config, the results, and both validation widgets. `ResetToDefaults` resets
the source mode *first* because the Parameters toggle is locked while manual
mode is active (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1719-1730`).

## 5.6 CLI journeys

The CLI offers no interactivity: every journey is one command, one exit code.

### Validate a file

```mermaid
flowchart LR
    A["verify --file path<br/>src/OpdSimulator.Cli/Commands/VerifyCommand.cs:20"] --> B["DataLoaderFactory.Create<br/>:38"]
    B --> C["loader.Load<br/>:39"]
    C --> D["ValidateReturningIssues<br/>:41"]
    D --> E{"issues.Count"}
    E -- 0 --> F["stdout: valid, row count, stage pairs<br/>:46<br/>exit 0"]
    E -- >0 --> G["stdout: every issue + count<br/>:51-53<br/>exit 1"]
```

`verify` prints every issue, never a summary that hides rows
(`src/OpdSimulator.Cli/Commands/VerifyCommand.cs:9-11`, `:51-53`).

### Fit distributions

`fit` requires `--file`, optionally takes family, stage, α, mode and unit, and
writes a JSON report. It computes inter-arrival gaps, fits the chosen family,
runs χ², then repeats for the selected service stages
(`src/OpdSimulator.Cli/Commands/FitCommand.cs:94-120`). Unknown family and
invalid α/mode/unit are usage errors (exit 2) before any file is read
(`:50-84`).

### Run a multi-stage network

`simulate-network` takes λ, comma-separated `--c` and `--mu`, optional stage
names, p_exit, calendar options, a cap, a horizon and a seed
(`src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs:35-48`). It refuses
mismatched list lengths (`:83`), p_exit on fewer than three stages (`:96`), and
`--days` together with `--horizon` (`:120`). `--verbose` prints pre-run ρᵢ
(`:179`).

### Trace

`trace` runs the deterministic engine with a `TextWriterTraceSink`, writing to
stdout or `--output`, at a requested level, with an optional real-clock start
(`src/OpdSimulator.Cli/Commands/TraceCommand.cs:32-45`). It exists so a viva can
walk one event at a time.

### Validate against theory

`validate` is the analytical comparison command. It accepts λ, μ, servers,
horizon, seed, `--ca2`, `--cs2`, `--model`, and `--out`
(`src/OpdSimulator.Cli/Commands/ValidateCommand.cs:63-122`). It is the CLI
counterpart of the GUI's Analytical validation widget.
