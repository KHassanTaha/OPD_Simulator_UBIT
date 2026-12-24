# Section 13 — Decisions Evidenced in the Code

The source cites its own decision identifiers in comments (`D-xxx`). This
section lists the ones that are visible in allowed files and states what the
code at that point actually does. It is a register of **implemented
decisions**, not a reproduction of any external decision log, and the summary
is read off the cited code.

> Scope note: 90 distinct `D-` identifiers appear in the scanned C# and XAML —
> 89 across `src/**/*.cs` and `src/**/*.axaml`, plus `D-048` in
> `scripts/sample-data-generator/Program.cs:83`. 68 of them are expanded in
> §13.1–§13.11; the other 22 are listed in §13.12 with no claimed rationale.
> Two further identifiers, `D-152` and `D-156`, occur only in
> `scripts/generate-3stage-variable-fixture.py:72` and `:88`, a Python fixture
> generator outside the C# inventory, so they are not expanded here. The
> register is honest about its depth: it reports what the cited code enforces,
> never why the choice was made.

## 13.1 Determinism and the RNG

| ID | Decision as enforced by code | Evidence |
|---|---|---|
| D-017 | When several servers are idle, select uniformly at random rather than lowest index. The lowest-index policy is retained as a separate class and documented as the Milestone-1 latent bug. | `src/OpdSimulator.Core/Servers/RandomIdleSelection.cs:17`; `src/OpdSimulator.Core/Servers/LowestIdSelection.cs:17`; `src/OpdSimulator.Core/Servers/IServerSelectionPolicy.cs:19` |
| D-054 | The exponential path must stay bit-identical to the legacy sampler so the seed-42 regression (served 29,892, mean wait 0.724) remains a metric-level guard. | `src/OpdSimulator.Core/Engine/Engine.cs:138-140`, `:300-303`; `src/OpdSimulator.Core/Stages/NetworkTopology.cs:187` |
| D-057 | The trace wraps the RNG passively: it counts draws and records the last deviate without consuming an extra draw. | `src/OpdSimulator.Core/Engine/Engine.cs:113`; `src/OpdSimulator.Core/Trace/TraceRandomSource.cs:27` |
| D-110 | Every run mode records a trace, and the calendar overload forwards the sink; `DiagnosticTrace` remains the recommended hand-walk mode. | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:62`; `src/OpdSimulator.Core/Engine/Engine.cs:227` |

## 13.2 Network and routing

| ID | Decision | Evidence |
|---|---|---|
| D-006 | The engine is N-stage generic: every stage is treated identically and a single-stage run is a topology of length one. | `src/OpdSimulator.Core/Stages/Stage.cs:13`; `src/OpdSimulator.Core/Stages/NetworkTopology.cs:475` (`CreateSingleStage`) |
| D-007 | λᵢ is the inflow after upstream exits; amended to a probability-mass propagation when bypass was added. | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:20-25`, `:309` |
| D-139 | A single-stage network with fitted p_exit = 1.0 is not refused; exit routing is normalised to 0 because every patient leaves after the only stage. | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:57`, `:108-116` |
| D-179 | Direct-to-Doctor bypass: p_bypass routes a patient past the skipped stage to the terminal stage; the data layer counts bypassers separately from p_exit. | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:42-50`; `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs:114`; `src/OpdSimulator.Data/Preprocess/PExitResult.cs:18` |
| D-189 | The bypass draw fires at the stage **before** the skipped one, or at arrival when S = 0, to avoid double-counting in a 3-stage chain. | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:109`; `src/OpdSimulator.Core/Engine/Engine.cs:646-660` |
| D-190 | The admitted-load cap constrains Screening-bound admissions only; bypassed arrivals do not consume a place. Cap rate = patients ÷ session length. | `src/OpdSimulator.Core/Engine/Engine.cs:1199-1204`, `:666`; `src/OpdSimulator.Core/Stages/NetworkTopology.cs:52`, `:130` |
| D-199 | `generatorDays` counts operating sessions, not calendar days; closed weekdays are stepped over and produce no per-session row. | `src/OpdSimulator.Core/Engine/Engine.cs:202-208`; `src/OpdSimulator.Core/Engine/SimulationResult.cs:137` |

## 13.3 Metrics and sessions

| ID | Decision | Evidence |
|---|---|---|
| D-009 | The daily cap resets each operating session. | `src/OpdSimulator.Core/Engine/Engine.cs:213` |
| D-018 | Operating time is first admitted arrival to last service end, summed per session, so overnight gaps do not dilute utilisation. | `src/OpdSimulator.Core/Engine/Engine.cs:460-464`; `src/OpdSimulator.Core/Engine/StageMetrics.cs:136` |
| D-191 | Backlog is captured at each session's close of arrivals; drain is measured from that close to the stage's last service end, clamped at 0. | `src/OpdSimulator.Core/Engine/Engine.cs:391-412`, `:476`; `src/OpdSimulator.Core/Engine/SimulationResult.cs:116-123` |
| D-193 | Per-stage last-service-end is tracked separately from the system-wide last service end, because the utilisation denominator is system-wide. | `src/OpdSimulator.Core/Engine/Engine.cs:1030-1035` |
| D-201 | Wait samples carry the clock time so they can be attributed to a session without changing the histogram values. | `src/OpdSimulator.Core/Engine/Engine.cs:739-742` |
| D-202 | Refused arrivals are reported as one total, not split by reason (outside window vs over cap). | `src/OpdSimulator.Core/Engine/SimulationResult.cs:98`; `src/OpdSimulator.Core/Engine/Engine.cs:672` |

## 13.4 Input and fitting

| ID | Decision | Evidence |
|---|---|---|
| D-004 | Excel loading uses ClosedXML and reads the first worksheet, row 1 as header. | `src/OpdSimulator.Data/Loaders/ExcelLoader.cs:10` |
| D-103 | Turning an optional section off clears its stale inline errors; OFF means "not supplied". | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:911` |
| D-104 | A loaded file is carried as a binding (dataset + verdict + fitted parameters) and previewed from the same object the run will use. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1415`; `src/OpdSimulator.App/Models/DataBindingResult.cs:30` |
| D-112 | The Stages section is topology only; service-rate editing is conditional, and a missing μ names the stage. | `src/OpdSimulator.App/ViewModels/StageRow.cs:20`; `src/OpdSimulator.App/Services/SimulationCoordinator.cs:74-77` |
| D-125 | Typed values are converted to the engine's native minutes at the parameter boundary. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:3084` |
| D-144 | The fitter rejects degenerate samples rather than producing a wrong distribution silently. | `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs:266` |
| D-147 | A stage may declare a family whose spread is required; the spec is carried whole and only its mean is replaced. | `src/OpdSimulator.Core/Stages/StageSpec.cs:55`; `src/OpdSimulator.App/Services/SimulationCoordinator.cs:327-341` |
| D-154 | A fitted distribution records its origin so verification compares against the configured spec, not a refit. | `src/OpdSimulator.Data/Fitting/FittedDistribution.cs:82`; `src/OpdSimulator.App/ViewModels/MainViewModel.cs:479-485` |
| D-159 | A Default-provenance stage covered by the file leaves the manual slot null so the fitted fallback wins, while the spec is built from the fitted rate. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:3131-3141` |
| D-172 | The observation window is the operating time the file covers, not the wall-clock span. | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:115`; `src/OpdSimulator.App/Services/ObservationWindowService.cs:56` |
| D-173 | The user chooses MLE or window λ; the chosen estimate drives the run. | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:56`; `src/OpdSimulator.App/Services/SimulationCoordinator.cs:130-140` |
| D-175 | An optional `session_date` column, when present, must parse. | `src/OpdSimulator.Data/Validation/DataValidator.cs:20` |
| D-211 | A configured arrival distribution replaces the Poisson process; a null spec keeps the legacy path for draw-sequence stability. | `src/OpdSimulator.Core/Engine/Engine.cs:308-318`; `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:204` |

## 13.5 UI architecture and gating

| ID | Decision | Evidence |
|---|---|---|
| D-105 | Run mode selects the engine overload; `DiagnosticTrace` is the only mode that records a full trace, and the calendar modes now also populate the trace widget. | `src/OpdSimulator.App/Models/RunMode.cs:6`; `src/OpdSimulator.App/Services/SimulationCoordinator.cs:218-221` |
| D-115 | Banner severity drives the accent colour through an enum, not a bool. | `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs:9` |
| D-121 | Utilisation bars show each server's contribution to its stage mean, so stages with different `c` are comparable. | `src/OpdSimulator.App/Services/ChartControlBuilder.cs:494` |
| D-122 | Queue series are decimated but always keep the first and last point. | `src/OpdSimulator.App/Services/QueueLengthChartService.cs:15` |
| D-128 | Start is a completeness gate: disabled until the mode's required fields are valid, with a message naming what is missing. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2840-2911` |
| D-137 | The 100,000-minute steady-state threshold is shared by the GUI widget and the CLI. | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:38`; `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:81` |
| D-141 | The Fluent accent is pinned to the brand green by mutating the Light and Dark palettes, because the OS accent otherwise leaks. | `src/OpdSimulator.App/App.axaml.cs:69`, `:101-131` |
| D-150 | Service families are per stage; the default applies only to new rows, and "Apply to all" is explicit. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:62-73`; `src/OpdSimulator.App/ViewModels/StageRow.cs:276` |
| D-151 | A stage row has one inline error channel; a spread error suppresses the row-level error to avoid two messages. | `src/OpdSimulator.App/ViewModels/StageRow.cs:171` |
| D-160 | Utilisation bars are on a contribution scale. | `src/OpdSimulator.App/Services/ChartControlBuilder.cs:108` |
| D-163 | Stage colour is centralised in one palette and a legend names each series. | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:134`; `src/OpdSimulator.App/Services/StageColourPalette.cs:32` |
| D-183 | Stability is a pure three-band classifier over ρ with named thresholds. | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:5`, `:63` |
| D-225 | A control hidden by mode is hidden, not dimmed. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:190` |
| D-233 | p_exit override provenance is tracked like μ provenance. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:593` |
| D-236 | The stage list remembers whether it is the data's own or user-shaped; adoption stops after a user edit. | `src/OpdSimulator.App/Models/StageListProvenance.cs:9`; `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1506-1524` |
| D-240 | There is one unit axis; the Simulation panel's unit choice is the only one. | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:119` |
| D-242 | One μ resolver feeds the run, the label and the ρ preview. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2775`; `src/OpdSimulator.App/ViewModels/StageRow.cs:134` |
| D-243 | Routing indices are derived from stage count and probability in one place, so the preview and the run cannot disagree. | `src/OpdSimulator.App/Models/SimulationParameters.cs:202-245`; `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2057-2059` |

## 13.6 Persistence

| ID | Decision | Evidence |
|---|---|---|
| D-185 | `WidgetPreferences.Load(path)` must bind the loaded object to the path it was given. Returning the deserialised object silently used the default path, so a temp-file load wrote to the developer's real settings. The fix constructs with `filePath` explicitly. | `src/OpdSimulator.App/Services/WidgetPreferences.cs:70-82` |
| — | Only widget visibility and collapsed sections persist; configuration, data and results do not. | `src/OpdSimulator.App/Services/WidgetPreferences.cs:1-10`, `:40-46` |

D-185 is worth reading in full because the code comment is the evidence for
both the defect and the fix: the wrong constructor path is named at `:76-79`,
and the corrected construction is at `:80`. Any future change that removes
the explicit path re-introduces the defect.

## 13.7 Dialogs and test discipline

| ID | Decision | Evidence |
|---|---|---|
| D-164 | The "View calculations" dialog is driven by structured rows, with Copy as a dialog action. | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:403`; `src/OpdSimulator.App/Controls/CalculationsDialog.axaml.cs:38` |
| D-165 | The dialog was re-laid-out into a two-column render with a pinned footer. | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:1086`; `src/OpdSimulator.App/Controls/CalculationsDialog.axaml:16` |
| D-166 | Nothing at the call site sets Width/MinWidth/MaxWidth; sizing lives in the dialog's XAML, so a test cannot render a different size than the app. | `src/OpdSimulator.App/Views/ResultsPanel.axaml.cs:46-49` |
| D-169 | The footer is pinned and the body scrolls; a resize must be exercised by a test. | `src/OpdSimulator.App/Controls/CalculationsDialog.axaml:16` |
| D-170 | The inset lives on a content border, not on the `ScrollViewer`. | `src/OpdSimulator.App/Controls/CalculationsDialog.axaml:62` |
| D-178 | Historical utilisation is computed from the loaded file and the user-recorded server counts; the widget is explicit that the counts are a receipt, not a run input. | `src/OpdSimulator.App/Services/HistoricalMetricsService.cs:150` (`ComputeFor`); `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs:208` |
| D-184 | The event trace is pinned and no longer appears in the widget-visibility picker. | `src/OpdSimulator.App/Views/ResultsPanel.axaml:21`; `src/OpdSimulator.App/Services/WidgetPreferences.cs:5-9`, `:40-46` |
| D-187 | Numeric table columns are right-aligned. | `src/OpdSimulator.App/Views/ResultsPanel.axaml:167` |
| D-198 | The Input tab needs a trailing scroll buffer; without it the last card could not be fully reached. | `src/OpdSimulator.App/Views/InputTab.axaml:293` |
| D-200 | The results panel is one scroll region, not nested scrollers. | `src/OpdSimulator.App/Views/ResultsPanel.axaml:37` |

## 13.8 Validation and analytical comparison

| ID | Decision | Evidence |
|---|---|---|
| D-208 | The analytical widget supports M/M/c, M/G/c and G/G/c. | `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:62`; `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:71` |
| D-210 | `validate` writes `validation_report.txt` as the simulated-vs-analytical deliverable. | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:12`, `:36` |
| D-212 | The CLI refuses a horizon below the steady-state threshold, matching the widget. | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:143` |
| D-213 | The validation run samples the same distributions the analytical model describes. | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:23` |

## 13.9 Load-time auto-fit

| ID | Decision | Evidence |
|---|---|---|
| D-231 | The family choice runs off the UI thread on load, with a generation counter so a newer file wins. | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:196`, `:225-264`; `src/OpdSimulator.App/Services/AutoFitService.cs:34` |
| D-232 | Data-derivable fields carry provenance (default vs user-set vs fitted). | `src/OpdSimulator.App/Models/FieldProvenance.cs:10` |
| D-235 | The winning arrival family and chi-square p-value are exposed for the Input Analysis caption. | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1163` |
| D-237 | A fit that cannot choose a family discloses why and writes nothing. | `src/OpdSimulator.App/Services/AutoFitService.cs:40` |
| D-245 | A stage reverts to its previous model when a fitted spec is rejected. | `src/OpdSimulator.App/ViewModels/StageRow.cs:742` |

## 13.10 Decisions with no identifier but clear code evidence

These are design choices the code makes that no `D-` comment names. They are
listed because a reader will otherwise assume they were accidental:

| Choice | Evidence | Consequence |
|---|---|---|
| Two exponential samplers | `src/OpdSimulator.Core/Distributions/ExponentialSampler.cs:11`; `src/OpdSimulator.Core/Distributions/ExponentialDistributionSampler.cs:12` | Duplication kept for draw-sequence compatibility |
| Two loggers in the CLI | `src/OpdSimulator.Cli/Program.cs:199-220` | Clean stderr, full trace in file |
| Generation counters instead of cancellation | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:196`; `src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs:51`; `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs:77` | Superseded work finishes and is dropped |
| No locks in the App | No `lock (` in `src/OpdSimulator.App` | Workers own their inputs; UI mutation is posted |
| Crash dialog is a plain `Window` | `src/OpdSimulator.App/Services/CrashReporter.cs:144-152` | Works even if theming is broken |
| One file picker | `src/OpdSimulator.App/Views/MainWindow.axaml.cs:36-57` | Both upload buttons share behaviour |

## 13.11 Stale comments and drift found while reading

Being a reference, this section records places where a comment contradicts
the code beside it. They are not decisions; they are maintenance hazards.

| Location | Comment says | Code does |
|---|---|---|
| `src/OpdSimulator.App/ViewModels/MainViewModel.cs:463-466` | "the engine samples every stage exponentially regardless of the configured family" | Per-stage samplers are built and applied (`:479-485`; `src/OpdSimulator.Core/Engine/Engine.cs:304-306`) |
| `src/OpdSimulator.Cli/Program.cs:29-41` | Usage lists seven commands | Switch handles eight (`:95-106`) |
| `appsettings.template.json` | Implies runtime configuration | No code reads it (§11.2) |
| `src/OpdSimulator.App/Services/CrashReporter.cs:27` | `simulationState` is "populated by the run coordinator from Phase 5" | No caller supplies it |
| `src/OpdSimulator.Core/Engine/Engine.cs:255-257` (validate/seed order) | — | Correct, but the line numbers shifted; the comment refers to behaviour, not lines |

## 13.12 Identifiers observed but not expanded

The following 22 identifiers appear in the scanned C#/XAML but not in any
table above. Their surrounding code did not state a decision this reference can
summarise without guessing, so they are named rather than explained:

`D-008`, `D-015`, `D-037`, `D-048`, `D-080`, `D-100`, `D-107`, `D-113`,
`D-114`, `D-126`, `D-142`, `D-143`, `D-146`, `D-157`, `D-162`, `D-171`,
`D-174`, `D-176`, `D-194`, `D-197`, `D-229`, `D-244`.

A future revision can expand each by reading the code around its citation.
The identifier is not a substitute for the rule; where the rule mattered, it
is in §13.1–§13.11 with the line that enforces it.
