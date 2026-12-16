# Section 6d — Module Reference: `OpdSimulator.App`

`OpdSimulator.App` is the largest project: **69 tracked `.cs` files** (66 under
subfolders plus 3 at the project root) and 16,148 lines. It references Core,
Data and the Avalonia/CommunityToolkit/LiveCharts stack (§3). It is MVVM:
views own layout and dialog hosting, view models own state and commands,
services own pure computation.

Every file in the project appears below.

---

## 6d.1 Project root

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Program.cs` | `Program` | `:12` | Entry point; Serilog then Avalonia (§4.2) |
| `src/OpdSimulator.App/App.axaml.cs` | `App` | `:21` | Global handlers, accent pinning, main window (§4.3–4.4) |
| `src/OpdSimulator.App/CourseInfo.cs` | `CourseInfo` | `:8` | Course identity constants for the welcome card |

`CourseInfo` exists so the course name, members and professor are written
once and the welcome card XAML holds no course details (`:8-31`).

---

## 6d.2 `Models/` — the data seams

| File | Type | Line | Role |
|---|---|---|---|
| `src/OpdSimulator.App/Models/SimulationParameters.cs` | `SimulationParameters` (record) | `:29` | The validated run input |
| `src/OpdSimulator.App/Models/SimulationParameters.cs` | `LambdaSource` (enum) | `:280` | MLE vs observation-window λ |
| `src/OpdSimulator.App/Models/DataBindingResult.cs` | `DataBindingResult` | `:30` | What a loaded file contributes |
| `src/OpdSimulator.App/Models/DataSourceMode.cs` | `DataSourceMode` (enum) | `:8` | Path A vs Path B |
| `src/OpdSimulator.App/Models/RunMode.cs` | `RunMode` (enum) | `:9` | ClinicDay / MultiDay / DiagnosticTrace |
| `src/OpdSimulator.App/Models/TimeUnit.cs` | `TimeUnit` (enum) + `TimeUnits` | `:16`, `:41` | Display/input unit |
| `src/OpdSimulator.App/Models/FieldProvenance.cs` | `FieldProvenance` (enum) | `:10` | Who last set a field |
| `src/OpdSimulator.App/Models/MuProvenance.cs` | `MuProvenance` (enum) | `:25` | Where μ came from |
| `src/OpdSimulator.App/Models/StageListProvenance.cs` | `StageListProvenance` (enum) | `:9` | Data's stage list vs user-shaped |
| `src/OpdSimulator.App/Models/FitReport.cs` | `FitReport` (record) | `:13` | One fit + chi-square verdict pair |

### `SimulationParameters`

This is the convergence point of the two configuration paths. Its positional
parameters (`:30-44`) are the complete run input: `ParameterMode`,
inter-arrival family, manual λ, stage names, server counts, manual per-stage
μ, `RunMode`, horizon, generator days, start day, daily cap, seed, p_exit
override and trace-level name. `ServiceFamilies` (`:73`) is per-stage because
the UI always allowed per-stage families and an earlier single-family field
collapsed them to stage 0 (D-126). `PBypassOverride` (`:62`) is an init
property so it can default to null without forcing defaults onto later
positional parameters.

The routing helpers (`:202-245`) are the **only** place exit stage, bypass
stage and bypass destination are derived from probabilities. The GUI and the
coordinator call these rather than re-deriving indices; this is what keeps a
3-stage and a 2-stage network consistent.

### `DataBindingResult`

`IsUsable` is a conjunction, not a flag (`:46`): a dataset must exist, there
must be no error, and the issue list must be empty. That definition is what
the Start gate reads. `WindowLambda` (`:57`), `ObservedWindow` (`:63`) and
`SessionDates` (`:69`) support the observation-window λ estimate;
`FittedBypassProbability` (`:81`) and the two counts (`:84`, `:87`) carry the
bypass evidence.

---

## 6d.3 `Services/` — computation without UI

Twenty files. They fall into five groups.

### A. Data and run orchestration

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Services/DataAnalyzer.cs` | `DataAnalyzer` | `:15` | File → `DataBindingResult` |
| `src/OpdSimulator.App/Services/SimulationCoordinator.cs` | `SimulationCoordinator` | `:67` | Parameters → `RunOutcome` |
| `src/OpdSimulator.App/Services/SimulationCoordinator.cs` | `RunOutcome` (record) | `:22` | Engine result + fits + trace + error |
| `src/OpdSimulator.App/Services/AutoFitService.cs` | `AutoFitService` | `:34` | Load-time background family choice |
| `src/OpdSimulator.App/Services/AutoFitService.cs` | `AutoFitReport`, `StageAutoFit` | `:23`, `:13` | Per-stage fit report |
| `src/OpdSimulator.App/Services/FitsService.cs` | `FitsService` | `:13` | One series → `FitReport` |

`DataAnalyzer.Analyze` (`:22`) is the GUI twin of `simulate-data`: it detects
stages in clinic order, computes λ two ways, μ per stage and p_exit/p_bypass.
Its within-session gap filter (`:171-200`) is the GUI's guard against treating
an overnight closure as an inter-arrival time.

`SimulationCoordinator.Run` (`:91`) is the single conversion from a
`SimulationParameters` to an engine call. It applies the μ precedence chain,
builds the topology and calendar, chooses the engine overload by `RunMode`,
collects trace events and converts known refusals into `RunOutcome.Error`
rather than exceptions. The constants at `:70-81` are the user-facing refusal
strings, including the one that says a fitted p_exit of exactly 1 cannot
produce a runnable network.

`AutoFitService` is deliberately separate from `FitsService`: the load-time
pass chooses the family and must be cancellable by generation, while
`FitsService` produces the report rows the Results panel displays.

### B. Statistical and historical analysis

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Services/HistoricalMetricsService.cs` | `HistoricalMetricsService` | `:131` | Historical utilisation from file + recorded servers |
| `src/OpdSimulator.App/Services/ObservationWindowService.cs` | `ObservationWindowService` | `:56` | How much operating time the file covers |
| `src/OpdSimulator.App/Services/AnalyticalValidationService.cs` | `AnalyticalValidationService` | `:71` | Simulated vs closed-form per stage |
| `src/OpdSimulator.App/Services/SimulationVerificationService.cs` | `SimulationVerificationService` | `:68` | Output-side chi-square |
| `src/OpdSimulator.App/Services/InputAnalysisService.cs` | `InputAnalysisService` | `:126` | Input-side histograms and chi-square |
| `src/OpdSimulator.App/Services/ModelNotationParser.cs` | `ModelNotationParser` | `:12` | "M/M/3" → families + servers |

`ObservationWindowService` fixes the two operating-day constants at `:59-63`
(165 minutes per session, 27.5 hours per day) and resolves a window from file
dates, session dates, a custom hour count, or a selected option (`:103-192`).
Because it returns an `ObservationWindow?`, an unparseable date column
degrades to "no window" instead of a wrong λ.

`AnalyticalValidationService.MinimumSteadyStateMinutes = 100_000` (`:81`) is
the guard that prevents a short run being compared against a steady-state
formula. `ComputeForStage` (`:95`) returns null when the inputs are outside
the model's validity, and `Compare` / `TryCompare` (`:169`, `:220`) produce
the table rows.

`SimulationVerificationService.VerifyAll` (`:83`) re-fits the engine's own
output; it is the closing of the loop that Path B needs (§5.3).

`ModelNotationParser` returns a nested `ParsedModel` record
(`src/OpdSimulator.App/Services/ModelNotationParser.cs:31`); both family
properties are nullable so a G/G/c notation can mean "resolve from the data".

### C. Chart data and chart controls

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Services/ChartControlBuilder.cs` | `ChartControlBuilder` | `:32` | Build LiveCharts controls |
| `src/OpdSimulator.App/Services/QueueLengthChartService.cs` | `QueueLengthChartService` | `:78` | Decimated queue series |
| `src/OpdSimulator.App/Services/WaitHistogramService.cs` | `WaitHistogramService` | `:40` | Wait-time bins |
| `src/OpdSimulator.App/Services/UtilisationChartService.cs` | `UtilisationChartService` | `:93` | Per-server contribution bars |
| `src/OpdSimulator.App/Services/StageColourPalette.cs` | `StageColourPalette` | `:32` | One colour per stage |
| `src/OpdSimulator.App/Services/StabilityBandPalette.cs` | `StabilityBandPalette` | `:29` | Colour per stability band |

`ChartControlBuilder` builds five chart kinds at `:42`, `:78`, `:120`, `:252`
and `:319`. Keeping the LiveCharts construction here means view models hold
plain data records and the chart library is referenced from one service
rather than every view.

`UtilisationChartService` draws bars on a **contribution** scale (`:40`, `:100-107`),
so a 4-server stage and a 1-server stage are comparable rather than the
1-server bar dominating.

### D. Text and logging

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs` | `CalculationsTextBuilder` | `:63` | "View calculations" rows and text |
| `src/OpdSimulator.App/Services/CollectionTraceSink.cs` | `CollectionTraceSink` | `:11` | Bounded in-memory trace sink |
| `src/OpdSimulator.App/Services/CrashReporter.cs` | `CrashReporter` | `:16` | Crash file + dialog |
| `src/OpdSimulator.App/Services/WidgetPreferences.cs` | `WidgetPreferences` | `:11` | The only persisted UI state |

`CalculationsTextBuilder.Build` (`:100`), `BuildRows` (`:162`) and the
`NoRunMessage` (`:115`) are the single source of the calculations dialog's
content; the dialog itself only renders rows and offers Copy.

`CollectionTraceSink` caps the number of lines and drops the oldest
(`:19`, `:61-65`), which is why a long diagnostic run cannot exhaust memory.

`CrashReporter` writes `logs/crash-YYYYMMDD.log` and appends rather than
truncates (`:16-20`, `:101`); §10 covers its format.

`WidgetPreferences` stores widget visibility and collapsed sections only
(`:1-10`, `:40-46`) and explicitly documents that configuration, data and results
are not persisted. It is the reason the app starts empty (AGENTS §16.11).

---

## 6d.4 `ViewModels/` — state and commands

### The shell and the two panels

| File | Type | Line | Size | Role |
|---|---|---|---|---|
| `src/OpdSimulator.App/ViewModels/MainViewModel.cs` | `MainViewModel` | `:21` | 603 | Window shell; owns the panels |
| `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs` | `ConfigPanelViewModel` | `:27` | 3,571 | Left panel; all input state and gating |
| `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs` | `ResultsPanelViewModel` | `:167` | 1,327 | Right panel; all output state |

`MainViewModel` constructs `Config`, `Results`, `InputAnalysis`, `InputTab`
and the two validation view models (`:24-41`, constructor `:97`) and wires
their intent events (`:130-145`). Its job is routing, not computation:

- upload intent → one picker (`:363-383`);
- "use for simulation" → seed server counts once, switch tab (`:332-347`);
- Start → background run (`:418-461`);
- Clear All → reset config, results, both validation widgets (`:392-399`).

`ConfigPanelViewModel` is the largest file in the repository. Its significant
regions:

| Region | Lines | What it does |
|---|---|---|
| Option lists | `:51-91` | Distributions, families, start days, trace levels |
| Commands | `:153-172` | Start, Clear All, source mode |
| Visibility rules | `:192-195`, `:660-680` | Mode-dependent fields |
| Loaded-file adoption | `:1452-1585` | Analyse, adopt stages, mismatch |
| Server seeding | `:1650-1705` | Copy recorded counts once |
| Reset | `:1719-1730` | Source mode first, then defaults |
| μ resolution | `:2828-2835` | The precedence chain |
| Start gate | `:2840-2911` | Completeness + blocked message |

The Start gate is a completeness gate, not a try-then-banner gate. It gathers
fields that are visible **and in use**, adds mode-specific missing values, and
writes a human-readable `StartBlockedMessage` naming what is absent
(`:2840-2911`). `IsAutoFitting` is part of the block (`:2885-2888`), so Start
cannot race the load-time fit.

`ResultsPanelViewModel` owns every right-hand widget and its empty state. The
lifecycle is `StartRun` (`:245`) → `CompleteRun` (`:267`) → `Reset` (`:336`,
back to the welcome card). Each widget has one setter: metrics (`:378`),
backlog/drain (`:436`), session totals (`:504`), stability (`:572`),
utilisation (`:620`), queue length (`:661`), wait histogram (`:714`),
chi-square rows (`:890`) and trace rows (`:967`). The welcome view model is
created at `:189`; there is no auto-restore of a previous run.

### The stage row

`src/OpdSimulator.App/ViewModels/StageRow.cs` (990 lines) is one configurable stage. It owns:

- the validated `Servers` field and `Mu` field with blur-time validation
  (`ValidateMu` `:107`, `ValidateServers` `:961`);
- the model shortcut list (`ModelOptions` `:438`) parsed by
  `ModelNotationParser`;
- optional family-specific spread inputs (`NeedsShapeParameters` `:335`,
  `NeedsStdDev` `:342`, `NeedsShape` `:346`, `NeedsSpread` `:349`);
- data-fit application (`ApplyFamilies` `:677`, `ApplyServiceFamily` `:698`,
  `ApplyFittedSpec` `:832`, `UseDataFit` `:725`);
- provenance and warning text: `HasDataFit` (`:218`), fit-override warning
  (`:227`), μ-override warning (`:234`), coverage warning (`:241`).

A dedicated row view model exists so each row can own its own validation and
labels without the panel duplicating per-row logic.

### The Input tab and its widgets

| File | Type | Line | Role |
|---|---|---|---|
| `src/OpdSimulator.App/ViewModels/InputTabViewModel.cs` | `InputTabViewModel` | `:29` | Upload, preview, λ choice, fit cards |
| `src/OpdSimulator.App/ViewModels/InputPreviewViewModel.cs` | `InputPreviewViewModel` | `:26` | Preview columns/rows/invalid map |
| `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs` | `HistoricalMetricsViewModel` | `:120` | Recorded servers + historical ρ |
| `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs` | `HistoricalServerCountRow` | `:30` | One editable server count |
| `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs` | `HistoricalStageRow` | `:190` | One historical stage row |
| `src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs` | `InputAnalysisViewModel` | `:27` | Fixed input chart set |
| `src/OpdSimulator.App/ViewModels/InputAnalysisChartViewModel.cs` | `InputAnalysisChartViewModel` | `:16` | One chart card |
| `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs` | `SimulationVerificationViewModel` | `:59` | Output-side verification widget |
| `src/OpdSimulator.App/ViewModels/AnalyticalValidationViewModel.cs` | `AnalyticalValidationViewModel` | `:30` | Analytical comparison widget |

`InputTabViewModel.SetLoadedFile` (`:456`) is the single entry after a load;
`ApplyWindowLambda` (`:513`) writes the window estimate into the λ field;
`Clear` (`:645`) returns to the empty state. `SeedableServerCounts` (`:420`)
is a one-shot handoff: `AcknowledgeSeededServerCounts` (`:439`) clears it
after the config panel has consumed it, so a later visit cannot overwrite
hand-tuned values.

### Small shared view models

| File | Type | Line | Role |
|---|---|---|---|
| `src/OpdSimulator.App/ViewModels/ConfigFieldViewModel.cs` | `ConfigFieldViewModel` | `:12` | String value + error state + blur validation |
| `src/OpdSimulator.App/ViewModels/WelcomeCardViewModel.cs` | `WelcomeCardViewModel` | `:13` | Welcome card content from `CourseInfo` |
| `src/OpdSimulator.App/ViewModels/ToastItem.cs` | `ToastItem` | `:9` | One toast notification |
| `src/OpdSimulator.App/ViewModels/ControlsDemoViewModel.cs` | `ControlsDemoViewModel` | `:17` | Phase-2 control showroom data |

`ConfigFieldViewModel` is the unit the entire config panel is built from. Its
value setter clears an existing error (`:12-15`, `:32-35`), which is the
AGENTS §16.9 "valid after error clears immediately" rule implemented once
rather than per field.

### Row and result records declared beside their owner

These public types are small enough that the tables above name the owning
service or view model only. They are listed here so every public type in the
project has a §6 entry:

| File | Public types (declaration line) | Role |
|---|---|---|
| `src/OpdSimulator.App/Services/AnalyticalValidationService.cs` | `AnalyticalStageMetrics` (`:21`), `ComparisonRow` (`:42`) | Per-stage closed-form result; one comparison-table row |
| `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs` | `CalculationRowKind` (`:9`), `CalculationRow` (`:39`) | Row category; one rendered row |
| `src/OpdSimulator.App/Services/HistoricalMetricsService.cs` | `HistoricalStageMetrics` (`:32`), `HistoricalOperatingBasis` (`:88`) | Historical utilisation row; how operating time was derived |
| `src/OpdSimulator.App/Services/InputAnalysisService.cs` | `IInputChartData` (`:12`), `HistogramChartData` (`:38`), `ChiSquareChartData` (`:58`), `StageServiceFamily` (`:87`), `DataFitCaption` (`:97`), `DataFitCaptions` (`:109`) | Chart payloads and fit captions |
| `src/OpdSimulator.App/Services/ObservationWindowService.cs` | `ObservationWindowSelection` (`:20`) | Which window source the user picked |
| `src/OpdSimulator.App/Services/QueueLengthChartService.cs` | `QueueChartPoint` (`:11`), `QueueStageSeries` (`:18`), `QueueLengthChartData` (`:37`) | Decimated queue series |
| `src/OpdSimulator.App/Services/SimulationVerificationService.cs` | `VerificationReport` (`:19`) | Output-side verification result |
| `src/OpdSimulator.App/Services/UtilisationChartService.cs` | `UtilisationBarRow` (`:15`), `UtilisationStageReference` (`:55`), `UtilisationChartData` (`:74`) | Per-server bar, stage mean marker, chart payload |
| `src/OpdSimulator.App/Services/WaitHistogramService.cs` | `WaitHistogramData` (`:15`) | Wait-time bins |
| `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs` | `DiagnosticDurationPreset` (`:3562`) | Named durations for the diagnostic run |
| `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs` | `MetricRow` (`:18`), `StageMetricRow` (`:29`), `BacklogDrainRow` (`:55`), `SessionTotalRow` (`:76`), `TraceRow` (`:100`), `StabilityRow` (`:127`), `StageLegendItem` (`:141`), `ChiSquareRow` (`:148`) | Table and legend rows |
| `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs` | `VerificationChartViewModel` (`:22`) | One verification chart card |
| `src/OpdSimulator.App/ViewModels/StageRow.cs` | `ModelAutoFitRequestedEventArgs` (`:982`) | Row asks the panel to auto-fit |

---

## 6d.5 `Controls/` — reusable UI components

Fifteen files. Each is an `Avalonia` control with code-behind; all visuals
come from theme resources.

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.App/Controls/ValidatedField.axaml.cs` | `ValidatedField` | `:18` | FR-UI-17 label + watermark + unit + tooltip + error zone |
| `src/OpdSimulator.App/Controls/DropdownField.axaml.cs` | `DropdownField` | `:14` | Labelled searchable dropdown |
| `src/OpdSimulator.App/Controls/TimeUnitSelector.axaml.cs` | `TimeUnitSelector` | `:19` | Unit choice for rate/mean fields |
| `src/OpdSimulator.App/Controls/CollapsibleSection.axaml.cs` | `CollapsibleSection` | `:22` | Chevron section, optional toggle, two-way state |
| `src/OpdSimulator.App/Controls/InfoIcon.axaml.cs` | `InfoIcon` | `:13` | "?" tooltip + guide anchor |
| `src/OpdSimulator.App/Controls/PinnedFooterBar.axaml.cs` | `PinnedFooterBar` | `:12` | Always-visible primary action |
| `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs` | `ErrorBanner` | `:28` | Inline error surface |
| `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs` | `BannerSeverity` (enum) | `:9` | Severity → accent |
| `src/OpdSimulator.App/Controls/ThemedDialog.axaml.cs` | `ThemedDialog` | `:28` | Themed modal host |
| `src/OpdSimulator.App/Controls/ThemedDialog.axaml.cs` | `ThemedDialogResult` (enum) | `:11` | Which button closed it |
| `src/OpdSimulator.App/Controls/ThemedToast.axaml.cs` | `ThemedToast` | `:15` | One toast |
| `src/OpdSimulator.App/Controls/ChartCard.axaml.cs` | `ChartCard` | `:18` | Titled chart slot + empty state |
| `src/OpdSimulator.App/Controls/CalculationsDialog.axaml.cs` | `CalculationsDialog` | `:38` | Calculations window |
| `src/OpdSimulator.App/Controls/DataPreviewTable.axaml.cs` | `DataPreviewTable` | `:19` | Virtualised preview |
| `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs` | `PreviewColumn`, `PreviewRow`, `PreviewCell`, `ThemeBrush`, `SortDirection` | `:39`, `:91`, `:72`, `:24`, `:10` | Preview data model |
| `src/OpdSimulator.App/Controls/PlaceholderContent.axaml.cs` | `PlaceholderContent` | `:11` | Interim "coming in Phase N" card |
| `src/OpdSimulator.App/Controls/StageRowControl.axaml.cs` | `StageRowControl` | `:18` | One stage row layout |

`DataPreviewTable` is the most behaviour-heavy control: headers come from the
file, sort cycles ascending → descending → original, invalid rows are
red-flagged with a reason tooltip, and the rows are virtualised with
`ItemsRepeater` (`:12-18`). That is the FR-UI-20 performance contract
implemented in the control rather than in the view model.

`CollapsibleSection` exposes `IsExpanded` two-way so a preset or view model
can persist state (`:22-29`). `ThemedDialog` returns a typed result rather
than a bool, which is why callers can distinguish OK / Cancel / destructive
confirmation.

`PlaceholderContent` is currently the Help tab's content (§5.1). Its type
summary calls it interim shell filler, which is evidence that the embedded
manual is not yet rendered.

---

## 6d.6 `Views/` — layout and view-hosted dialogs

| File | Type | Line | XAML | Role |
|---|---|---|---|---|
| `src/OpdSimulator.App/Views/MainWindow.axaml.cs` | `MainWindow` | `:15` | 103 lines | Shell, tabs, one file picker |
| `src/OpdSimulator.App/Views/ConfigPanel.axaml.cs` | `ConfigPanel` | `:41` | 452 lines | Left panel + validation routing |
| `src/OpdSimulator.App/Views/ConfigPanel.axaml.cs` | `ConfigPanelValidation` | `:18` | — | Attached validation-key property |
| `src/OpdSimulator.App/Views/ResultsPanel.axaml.cs` | `ResultsPanel` | `:11` | 794 lines | Right panel + calculations dialog host |
| `src/OpdSimulator.App/Views/InputTab.axaml.cs` | `InputTab` | `:10` | 306 lines | Input tab host |
| `src/OpdSimulator.App/Views/InputAnalysisView.axaml.cs` | `InputAnalysisView` | `:10` | 50 lines | Input charts host |
| `src/OpdSimulator.App/Views/WelcomeCard.axaml.cs` | `WelcomeCard` | `:10` | 62 lines | Welcome card surface |
| `src/OpdSimulator.App/Views/ControlsDemo.axaml.cs` | `ControlsDemo` | `:12` | 158 lines | Control showroom |

Two view behaviours are worth naming because they are structural:

1. **The file picker lives in the view, once.** `MainWindow` assigns
   `vm.PickDataFileAsync = PickDataFileAsync` in its constructor
   (`src/OpdSimulator.App/Views/MainWindow.axaml.cs:21-25`); the method filters to `*.xlsx` and
   `*.csv` (`:44-47`). Both upload buttons route through it.
2. **Dialogs are opened by views, not view models.** `ResultsPanel`
   subscribes to `CalculationsRequested` and constructs
   `CalculationsDialog` (`src/OpdSimulator.App/Views/ResultsPanel.axaml.cs:22-36`, `:50-72`),
   passing rows and text. Nothing in `ResultsPanelViewModel` references a
   window type.

`ConfigPanel`'s attached property (`src/OpdSimulator.App/Views/ConfigPanel.axaml.cs:18`) is how
blur events are routed to the exact validator on the view model; it avoids a
`switch` on control names in code-behind.

---

## 6d.7 File coverage for this project

All 69 tracked App files are covered:

- project root — 3
- `Controls/` — 15
- `Models/` — 9
- `Services/` — 20
- `ViewModels/` — 15
- `Views/` — 7

`git ls-files 'src/OpdSimulator.App/**/*.cs' | wc -l` = 66 under subfolders;
`git ls-files 'src/OpdSimulator.App/*.cs' | wc -l` = 3 at the root.
