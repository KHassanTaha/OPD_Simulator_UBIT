# Section 7 — Data Flow

This section follows a value from the moment it enters the process to the
moment it is displayed. There are three entry streams (a data file, typed
parameters, and CLI arguments) and one convergence point
(`SimulationParameters`), exactly as the two-path contract requires.

## 7.1 The whole pipeline

```mermaid
flowchart TD
    F["File .xlsx / .csv<br/>user picks"] --> L["DataLoaderFactory.Create + Load<br/>Data/Loaders/DataLoaderFactory.cs:25"]
    L --> DS["DataSet (strings)<br/>Data/Loaders/DataSet.cs:12"]
    DS --> V["DataValidator.ValidateReturningIssues<br/>Data/Validation/DataValidator.cs:48"]
    V -->|issues| VR["ValidationIssue list<br/>→ preview tooltips / verify stderr"]
    V -->|clean| PP["Preprocess calculators<br/>inter-arrival, service, p_exit, p_bypass"]
    PP --> FITS["GeneralDistributionFitter.FitBest<br/>Data/Fitting/GeneralDistributionFitter.cs:93"]
    FITS --> CHI["ChiSquareTest.Run<br/>Data/Fitting/ChiSquareTest.cs:33"]
    CHI --> DBR["DataBindingResult<br/>App/Models/DataBindingResult.cs:30"]
    DBR --> CP["ConfigPanelViewModel.ResolveMu<br/>src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2775"]
    TYPED["Typed λ, μ, c, p_exit<br/>ConfigPanel fields"] --> CP
    CP --> SP["SimulationParameters<br/>App/Models/SimulationParameters.cs:29"]
    SP --> CO["SimulationCoordinator.Run<br/>src/OpdSimulator.App/Services/SimulationCoordinator.cs:91"]
    CO --> TOPO["NetworkTopology<br/>Core/Stages/NetworkTopology.cs:28"]
    TOPO --> ENG["Engine.Run<br/>Core/Engine/Engine.cs:143/175/227"]
    ENG --> SR["SimulationResult<br/>Core/Engine/SimulationResult.cs:46"]
    SR --> RP["ResultsPanelViewModel.CompleteRun<br/>src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:267"]
    SR --> VER["SimulationVerificationService.VerifyAll<br/>src/OpdSimulator.App/Services/SimulationVerificationService.cs:83"]
    SR --> ANA["AnalyticalValidationService.Compare<br/>src/OpdSimulator.App/Services/AnalyticalValidationService.cs:169"]
    CO --> TR["CollectionTraceSink.Lines/Events<br/>src/OpdSimulator.App/Services/CollectionTraceSink.cs:37-45"]
    TR --> RP
```

The important structural fact is that **no view model computes a statistic**.
View models hold strings, rows and chart data records; every number is
produced by a service or by Core. `ResultsPanelViewModel.CompleteRun` is a
distributor, not a calculator (`src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:267-326`).

## 7.2 Stream 1 — a data file

### Step 1: bytes → `DataSet`

`DataLoaderFactory.Create(path)` inspects the extension
(`src/OpdSimulator.Data/Loaders/DataLoaderFactory.cs:25`). `CsvLoader.Load`
(`src/OpdSimulator.Data/Loaders/CsvLoader.cs:26`) and `ExcelLoader.Load`
(`src/OpdSimulator.Data/Loaders/ExcelLoader.cs:25`) both produce a `DataSet`
whose cells are the **original text** (`src/OpdSimulator.Data/Loaders/DataSet.cs:43`).
No numeric conversion happens here, so an invalid cell can be reported as the
user typed it.

### Step 2: validation

`DataValidator.ValidateReturningIssues` (`src/OpdSimulator.Data/Validation/DataValidator.cs:48`)
returns every issue. The GUI converts that list into preview highlights
(`src/OpdSimulator.App/Services/DataAnalyzer.cs:47`); the CLI prints it
(`src/OpdSimulator.Cli/Commands/VerifyCommand.cs:41-53`). The throwing
`Validate` (`src/OpdSimulator.Data/Validation/DataValidator.cs:188`) is used only where a caller has already
decided to abort.

The blank-stage rule (`src/OpdSimulator.Data/Validation/DataValidator.cs:218-258`) decides whether a file is a
2-stage or 3-stage network. That decision propagates all the way to the
routing indices in `SimulationParameters.ExitStageIndexFor`
(`src/OpdSimulator.App/Models/SimulationParameters.cs:202`).

### Step 3: preprocess

| Quantity | Formula in code | Citation |
|---|---|---|
| Inter-arrival gap | `arrival[i] - arrival[i-1]` | `src/OpdSimulator.Data/Preprocess/InterArrivalCalculator.cs:12` |
| Service time | `end - start` per stage | `src/OpdSimulator.Data/Preprocess/ServiceTimeCalculator.cs:14` |
| p_exit | exits after Screening ÷ screened | `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs:42` |
| p_bypass | bypass count ÷ arrivals | `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs:114` |
| time parsing | text → minutes since midnight | `src/OpdSimulator.Data/Preprocess/TimeParser.cs:39` |

`PExitResult` keeps the numerator and denominator (`src/OpdSimulator.Data/Preprocess/PExitResult.cs:26`),
so a displayed p_exit can be audited against counts rather than trusted.

### Step 4: λ, two ways

`DataAnalyzer` computes both estimates because the UI offers both:

- **MLE**: `1 / mean(within-session gap)` (`src/OpdSimulator.App/Services/DataAnalyzer.cs:82-83`).
- **Observation window**: `arrivalCount / operatingMinutes`
  (`src/OpdSimulator.App/Services/DataAnalyzer.cs:106-108`).

The gap sample excludes gaps that cross a session boundary, computed by
`ComputeWithinSessionGaps` (`:186-200`). Its remark explains that an overnight
closure is not an inter-arrival time (`:171-184`). The two estimates can
disagree; the Input tab shows the divergence and the user chooses
(`src/OpdSimulator.App/ViewModels/InputTabViewModel.cs:287`, `:335-370`).

`LambdaSource` (`src/OpdSimulator.App/Models/SimulationParameters.cs:280`)
carries the choice into the run, and the coordinator honours it at
`src/OpdSimulator.App/Services/SimulationCoordinator.cs:130-140`.

### Step 5: μ per stage and the fit

For each detected stage, `DataAnalyzer` computes the mean service time and
inverts it (`src/OpdSimulator.App/Services/DataAnalyzer.cs:110-122`). The
distribution family is chosen separately by the auto-fit:

`GeneralDistributionFitter.FitBest` (`src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs:93`)
evaluates every family, runs `ChiSquareTest.Run`
(`src/OpdSimulator.Data/Fitting/ChiSquareTest.cs:33`) on each, rejects the
failures, and selects the simplest eligible fit. `ToSpec`
(`src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs:277`) produces the `DistributionSpec` the run
will carry.

The winning spec is applied to the stage row by `StageRow.ApplyFittedSpec`
(`src/OpdSimulator.App/ViewModels/StageRow.cs:832`), which also records the
chi-square p-value in the fit badge (`:204`, `:218`).

### Step 6: binding

`DataAnalyzer.Analyze` returns `DataBindingResult`
(`src/OpdSimulator.App/Models/DataBindingResult.cs:30`). `IsUsable` is true
only when a dataset exists, there is no error, and the issue list is empty
(`:46`). `ConfigPanelViewModel.ApplyLoadedFile` (`:1452`) stores it, adopts
the file's stages while the stage list is still the data's own
(`AdoptStagesFromDataIfDefault`, `:1506-1524`), and recomputes the mismatch
banner (`:1542-1585`).

## 7.3 Stream 2 — typed parameters

Typed values live in `ConfigFieldViewModel` instances. They become
`SimulationParameters` in `ConfigPanelViewModel.TryBuildRunParameters`
(`:3060`). The μ decision happens in `ResolveMu` (`:2775-2807`), and the code
states the precedence it implements:

1. **Manual mode**: the row's own μ field is the only source (`:2779-2782`).
2. **Fit mode, user-edited**: `MuProvenance.UserSet` wins (`:2784-2787`).
3. **Fit mode, otherwise**: the fitted rate wins (`:2789-2792`).
4. **Then** the comma-list μ (`:2794-2801`).
5. **Then** any typed fallback (`:2803-2807`).

This is the chain the UI label, the ρ preview and the run all read
(`EffectiveMu` at `:2829` is a thin wrapper). The coordinator sees only the
resulting `ServiceRates` / `ManualServiceRates` lists
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:297-343`).

### Unit conversion

The engine works in minutes. Typed values may be per hour, per day, per
session, or mean-wise. Conversion happens exactly once, in
`ConfigPanelViewModel.ToPerMinute` (called from `ResolveMu`), and the same
conversion feeds the label and the ρ preview. `TimeUnit` and `TimeUnits`
(`src/OpdSimulator.App/Models/TimeUnit.cs:16`, `:41`) define the options;
`FittingTimeUnits` (`src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:37`)
defines the statistical reporting units and the 165-minute session constant
(`:40`).

Fitted rates are **not** converted: they are already per-minute because the
data calculators work in minutes.

## 7.4 Convergence: `SimulationParameters`

Both streams produce the same record. Its fields are listed in §6d.2. Two
consequences follow from the definition:

- **No field may be populated by only one path.** If a future field is added,
  `TryBuildRunParameters` must set it in both modes; the coordinator has no
  mode switch for required inputs.
- **Routing indices are derived, never stored.** `ExitStageIndexFor`,
  `BypassStageIndexFor` and `BypassDestinationIndexFor`
  (`src/OpdSimulator.App/Models/SimulationParameters.cs:202-245`) compute from
  stage count and probability, so a 2-stage and 3-stage configuration cannot
  disagree about which stage is terminal.

## 7.5 Coordinator → engine

`SimulationCoordinator.Run` (`:91`) performs, in order:

| Order | Action | Citation |
|---|---|---|
| 1 | Fit reports for the loaded series | `:94`, `BuildFits` `:241` |
| 2 | Resolve p_exit and p_bypass | `:98`, `:102`, `:404`, `:430` |
| 3 | Refuse fitted p_exit = 1 with a downstream stage | `:110-116` |
| 4 | Resolve λ (manual → window → MLE) | `:130-140` |
| 5 | Build `StageSpec`s | `:141`, `:297` |
| 6 | Derive exit/bypass indices | `:148-167` |
| 7 | Build calendar and cap rate | `:180-196` |
| 8 | Relocate the arrival spec onto the resolved λ | `:203-206` |
| 9 | Build `NetworkTopology` | `:208-213` |
| 10 | Choose engine overload | `:218-221` |
| 11 | Convert refusals to `RunOutcome` | `:229-238` |

Step 8 is subtle: `DistributionSpecOperations.WithMean` preserves Ca² while
changing the mean (`:203-206`). Without it, a distribution typed against one
λ would make the topology refuse a mean/rate mismatch that the form could not
have known before the file was analysed.

The engine overload is a function of `RunMode`:

- `DiagnosticTrace` → `engine.Run(topology, seed, horizonMinutes, sink)`
  (`:219`);
- `ClinicDay` / `MultiDay` → `engine.Run(topology, calendar, generatorDays,
  seed, dailyCap, sink)` (`:221`).

## 7.6 Engine → results

The engine returns `SimulationResult`
(`src/OpdSimulator.Core/Engine/SimulationResult.cs:46`). Every downstream
consumer reads the same object:

- `ResultsPanelViewModel.CompleteRun` splits it into widgets
  (`:267-326`);
- `SimulationVerificationService.VerifyAll` re-fits the engine's own samples
  (`src/OpdSimulator.App/Services/SimulationVerificationService.cs:83`);
- `AnalyticalValidationService.Compare` compares per-stage metrics with the
  closed form (`src/OpdSimulator.App/Services/AnalyticalValidationService.cs:169`);
- `CalculationsTextBuilder.BuildRows` renders the audit trail
  (`src/OpdSimulator.App/Services/CalculationsTextBuilder.cs:162`).

The trace is a parallel output, not part of `SimulationResult`:
`CollectionTraceSink` receives events during the run and exposes `Lines` and
`Events` afterwards (`src/OpdSimulator.App/Services/CollectionTraceSink.cs:37-45`).
The coordinator copies both into `RunOutcome` (`:224-226`).

## 7.7 Persistence flow

The only value that crosses a process boundary is `WidgetPreferences`:

```mermaid
flowchart LR
    A["ResultsPanelViewModel ctor<br/>src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:192"] --> B["WidgetPreferences.Load()<br/>src/OpdSimulator.App/Services/WidgetPreferences.cs:60"]
    B --> C["%APPDATA%/OpdSimulator/ui.json<br/>DefaultFilePath :34-38"]
    D["User toggles widget<br/>src/OpdSimulator.App/Views/ResultsPanel.axaml:97-103"] --> E["Save()<br/>src/OpdSimulator.App/Services/WidgetPreferences.cs:97"]
    E --> C
```

The path is `Environment.SpecialFolder.ApplicationData` +
`OpdSimulator/ui.json` (`:34-38`), never the working directory. `Load` returns
defaults when the file is absent (`:60-93`), and the constructor stores the
resolved path (`:28-31`).

The comment at `:70-82` records a real defect and its fix: an earlier version
returned an object built by the parameterless constructor, which carried the
default path instead of the path the caller passed. The fix constructs with
`filePath` explicitly (`:80`). This is why a preferences object loaded from a
temp file no longer writes to the developer's real settings.

## 7.8 CLI data flow

The CLI has the same stages with different plumbing:

| Stage | GUI | CLI |
|---|---|---|
| Load + validate | `DataAnalyzer.Analyze` | `CliShared.TryLoadValidated` (`src/OpdSimulator.Cli/Commands/CliShared.cs:19`) |
| Fit | `AutoFitService` / `InputAnalysisService` | `FitCommand.Run` (`src/OpdSimulator.Cli/Commands/FitCommand.cs:34`) |
| Parameters | `TryBuildRunParameters` | command-line parsing in each command |
| Run | `SimulationCoordinator.Run` | direct `Engine.Run` calls |
| Output | view models | `TextWriter` + JSON report |

`simulate-data` is the closest CLI analogue of the GUI path: it computes λ
from arrivals, μ per stage and p_exit, then calls the engine directly
(`src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:198`, `:227`). It does
**not** use `SimulationCoordinator`; that type lives in the App project and
the CLI does not reference App. Consequently any coordinator-only rule (for
example the fitted-p_exit-equals-1 message) has no CLI counterpart. That is a
structural difference between the two front ends, visible in the project
references (`src/OpdSimulator.Cli/OpdSimulator.Cli.csproj` references Core and
Data only).
