# Section 14 — Tests and Verification

The repository has four test projects, one per production project, with no
shared test-utility project. 132 tracked `.cs` files carry **949 test
attributes** (`[Fact]`, `[Theory]`, `[AvaloniaFact]`, `[AvaloniaTheory]`) and
119 `[InlineData]` rows; a theory with 5 rows is one attribute and five cases,
so the number of executed test cases is higher than 945.

| Project | Test files | Test attributes | Production project referenced | Framework |
|---|---|---|---|---|
| `tests/OpdSimulator.Core.Tests` | 22 | 159 | `src/OpdSimulator.Core` | xUnit 2.4.2 |
| `tests/OpdSimulator.Data.Tests` | 14 | 114 | `src/OpdSimulator.Data` | xUnit 2.4.2 |
| `tests/OpdSimulator.Cli.Tests` | 10 | 31 | `src/OpdSimulator.Cli` | xUnit 2.4.2 |
| `tests/OpdSimulator.App.Tests` | 86 | 641 | `src/OpdSimulator.App` | xUnit + Avalonia.Headless 11.3.3 |

Counts come from `grep -rhcE '^\s*\[(Fact|Theory|AvaloniaFact|AvaloniaTheory)\]' tests`,
which matches only attributes on their own line. A looser search that matches
the strings anywhere finds one extra hit in
`tests/OpdSimulator.App.Tests/HeadlessScreenshot.cs:18`, where
`[AvaloniaFact]` is mentioned inside a comment; it is not a test.
The App project dominates because it holds the per-phase UI and screenshot
suites.

## 14.1 The harness

### Package set

Every test project uses the same base packages (`tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:17-30`):
`Microsoft.NET.Test.Sdk` 17.6.0, `xunit` 2.4.2, `xunit.runner.visualstudio`
2.4.5 with `PrivateAssets=all`, and `coverlet.collector` 6.0.0. There is no
assertion library beyond xUnit's own, and no mocking library anywhere: tests
construct real objects and real files.

The App project adds three Avalonia packages
(`tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj:21-23`):
`Avalonia`, `Avalonia.Headless` and `Avalonia.Headless.XUnit`, all 11.3.3 —
the same version the App references.

### Headless application bootstrap

`TestAppBuilder` boots the **real** `App` class on Avalonia's headless platform
with Skia drawing enabled
(`tests/OpdSimulator.App.Tests/TestAppBuilder.cs:17-20`), and the assembly
attribute at `:6` installs it for every `[AvaloniaFact]`. The doc comment
states the intent: exercise the actual startup path — XAML load, merged
`src/OpdSimulator.App/Assets/Theme.axaml` + `src/OpdSimulator.App/Assets/Motion.axaml`, lifetime wiring — without a display server
(`:10-14`).

`UseHeadlessDrawing = false` matters: with headless drawing the renderer
produces no pixels, so `CaptureRenderedFrame` could not be used for screenshot
evidence.

### Serialisation of the two UI-sensitive assemblies

Both the App and CLI test assemblies disable xUnit's parallelisation
assembly-wide, for different concrete reasons recorded in the source:

| Assembly | Attribute | Stated reason |
|---|---|---|
| App | `[assembly: CollectionBehavior(DisableTestParallelization = true)]` (`tests/OpdSimulator.App.Tests/TestParallelization.cs:9`) | The headless platform keeps process-global rendering state and one shared session; parallel classes made `CaptureRenderedFrame` intermittently return `null` and threw `PlatformNotSupportedException` from `Dispatcher.PushFrame` (`:3-8`) |
| CLI | same (`tests/OpdSimulator.Cli.Tests/CollectionBehavior.cs:6`) | The CLI tests share the static `Serilog.Log.Logger`, so parallel classes corrupted the sink-event assertion in `CliRefusalTests` (`:3-5`) |

The Core and Data assemblies do not disable parallelisation; neither touches a
process-global renderer or a static logger, so their classes run concurrently.

### The screenshot helper

`HeadlessScreenshot.Capture` (`tests/OpdSimulator.App.Tests/HeadlessScreenshot.cs:36`)
forces a layout pass, drains the dispatcher, ticks the headless render timer,
and captures, retrying up to 10 times before `Assert.NotNull`
(`:27`, `:40-57`). Two decisions are documented in its comment (`:17-23`):

- it stays **synchronous**, because an `async [AvaloniaFact]` intermittently
  threw `PlatformNotSupportedException` from `Dispatcher.PushFrame` on
  Avalonia.Headless 11.3.3;
- it fails loud rather than returning a blank PNG (`:56`).

### Shared test data helper

`TestStageFamilies.AllExponential` (`tests/OpdSimulator.App.Tests/TestStageFamilies.cs:28`)
maps a binding's stage names to `StageServiceFamily(name, Exponential)`. It
exists because Phase 8L replaced a single service-family string with one entry
per stage, and the pre-8L tests all meant "every stage exponential"
(`:12-19`). The mapping is **by name**, so a two-stage file gets two entries.

## 14.2 What Core tests assert

The Core suite is the mathematical guard. Its files fall into four groups.

### Engine behaviour (`tests/OpdSimulator.Core.Tests/EngineTests.cs`, 21 tests)

| Assertion | Test |
|---|---|
| Same seed → identical results | `Run_SameSeed_TwoRuns_ProduceIdenticalResults` |
| M/M/1 average wait within 15 % of the closed form | `Run_MatchesAnalyticalMM1_AverageWaitWithin15Percent` |
| Utilisation is sane; throughput approaches λ | `Run_StableConfig_ProducesSaneUtilisation`, `Run_StableConfig_ThroughputApproachesArrivalRate` |
| **Milestone-1 golden values** | `Run_M1Regression_SingleStage_GoldenValues` |
| Wait samples and queue series exist for the charts | `Run_SamplesWaitingTimesAndQueueSeries_ForP2Charts` |
| Later runs do not mutate earlier samples | `Run_WaitingTimeSamplesStartFromZero_AndAreUnchangedByLaterRuns` |
| Routing sends only the (1−p_exit) fraction on | `Run_ClinicNetwork_ExitProbability_RoutesOnlyFractionToDoctor` |
| Refusal names every unstable stage with its ρ | `Run_Network_DoctorOnlyUnstable_RefusesWithStageRho`, `Run_Network_MultipleStagesUnstable_ListsEveryStage` |
| Random idle selection balances load; lowest-id policy reproduces the imbalance | `Run_NetworkSymmetricServers2_RandomSelection_BalancesUtilisation`, `..._LowestIdPolicy_RecreatesImbalance` |
| Calendar admission, drain past the window, cap resetting daily, closed-day skipping | `Run_Calendar_*` (6 tests) |

The lowest-id test is notable: it asserts that the **old** selection policy
produces the imbalance, which is how the Milestone-1 latent bug is kept from
silently returning (see `D-017`).

### Session and per-session metrics

`tests/OpdSimulator.Core.Tests/Phase8TTests.cs` (15) and `tests/OpdSimulator.Core.Tests/Phase8T2SessionMetricsTests.cs` (8) assert that a
4-session run from Saturday spans five 1,440-minute blocks and reports four
sessions (`Run_FourSessionsFromSaturday_StopsAtTheEndOfWednesdayAndReportsFourSessions`),
that the cap resets per operating session (`Run_CapResetsOnEveryOperatingSession_NotOnEveryBlock`),
that refused arrivals are counted (`Run_CountsEveryArrivalTheCalendarRefused`),
and that per-session served counts sum to the whole-run count
(`PerSessionServed_SumsToWholeRunPatientsServed`).

### Distributions and topology

| File | Tests | Coverage |
|---|---|---|
| `tests/OpdSimulator.Core.Tests/DistributionSamplerTests.cs` | 18 | Mean and variance within 5 % for all six families; same-seed identity; factory rejection cases; the MathNet adapter delegates every override |
| `tests/OpdSimulator.Core.Tests/ArrivalDistributionTests.cs` | 8 | `WithMean` preserves Cv² for Gamma but not absolute spread; topology rejects a mean/rate mismatch; deterministic arrivals are exactly spaced; null spec keeps the legacy Poisson path |
| `tests/OpdSimulator.Core.Tests/StageFamilyDispatchTests.cs` | 6 | Default is exponential; heterogeneous M/M/1 + M/D/2 + M/M/3 runs; the exponential stage stays byte-identical to legacy |
| `tests/OpdSimulator.Core.Tests/AnalyticalModelsTests.cs` | 7 | Erlang-C by hand, Pollaczek–Khinchine, Kingman, Little's law across families |
| `tests/OpdSimulator.Core.Tests/NetworkTopologyTests.cs` | 10 | Effective λ per route, ρ = λ/(cμ), every offender listed, single-stage factory semantics |
| `tests/OpdSimulator.Core.Tests/BypassRoutingTests.cs` | 12 | Bypass draw timing, index validation, inflow summation at the trigger node, near-1 and zero probabilities |
| `tests/OpdSimulator.Core.Tests/StabilityTests.cs` | 4 | ρ > 1, ρ = 1, ρ < 1, and the ρ formula |
| `tests/OpdSimulator.Core.Tests/EventTests.cs`, `tests/OpdSimulator.Core.Tests/FELTests.cs`, `tests/OpdSimulator.Core.Tests/QueueTests.cs`, `tests/OpdSimulator.Core.Tests/ServerTests.cs`, `tests/OpdSimulator.Core.Tests/PatientTests.cs`, `tests/OpdSimulator.Core.Tests/SeededRandomSourceTests.cs`, `tests/OpdSimulator.Core.Tests/ExponentialSamplerTests.cs` | 3–6 each | Ordering, FIFO, busy-time accumulation, unit-interval draws, rate validation |

### Trace as a golden file

`tests/OpdSimulator.Core.Tests/TraceRegressionTests.cs` is the strongest single guard in the suite:

- `Trace_MatchesHandVerifiedGoldenFile` compares the rendered trace against
  `tests/OpdSimulator.Core.Tests/Fixtures/trace-5-patients.txt` (tracked, and
  copied to the output directory by
  `tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:33`).
- `GoldenLock_DetectsTamperedFixture` asserts the comparison actually fails on
  a modified copy, so the golden test cannot pass vacuously.
- `Trace_HasExactlyFiveOfEachEventType`, `Levels_DifferOnlyInDetailColumns`,
  `RngRows_TrackTheReferenceRandomSequence` pin the row structure and the
  level filtering.
- `Trace_AndStatistics_AgreeOnServedCountAndAverageWait` and
  `AttachingTraceSink_DoesNotChangeResults` assert that the two observability
  surfaces agree and that tracing is passive.

`tests/OpdSimulator.Cli.Tests/CliTraceTests.cs` asserts the **same** fixture
through the CLI (`Trace_DetailedLevel_MatchesHandVerifiedFixture`,
`Trace_StandardLevel_DropsStateColumnsAndRngRows`). The Core project copies the
fixture into the CLI test output explicitly
(`tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:26-28`), which is
why `tests/OpdSimulator.Cli.Tests/Fixtures/trace-5-patients.txt` is not a
separate tracked file.

## 14.3 What Data tests assert

| File | Tests | Coverage |
|---|---|---|
| `tests/OpdSimulator.Data.Tests/LoaderTests.cs` | 7 | CSV header/rows, missing trailing field → empty string, first-worksheet Excel read, factory dispatch by extension, missing file |
| `tests/OpdSimulator.Data.Tests/DataValidatorTests.cs` | 18 | Every rule: missing column, unmatched stage column, empty row, missing cell, invalid departure stage, out-of-order arrival, end-before-start, all issues collected, throwing vs non-throwing API, and the owner's validity table of rejected rows |
| `tests/OpdSimulator.Data.Tests/FittingTests.cs` | 15 | Each fitter recovers its parameters within 5 %; `FromSpec` conversions for all five families; `FromSpec` carries no likelihood; rejected spec names the missing field |
| `tests/OpdSimulator.Data.Tests/GeneralDistributionFitterTests.cs` | 13 | Family selection on 2,000-sample synthetic data per family; sample-size floor; AIC ordering against a manual calculation; `Deterministic` is not a candidate; a rejected candidate carries a NaN mean |
| `tests/OpdSimulator.Data.Tests/GammaFitterTests.cs` | 7 | Zeros are excluded from likelihood but kept for the moment match; AIC stays finite so Gamma cannot win by default |
| `tests/OpdSimulator.Data.Tests/LognormalFitterTests.cs` | 5 | Any non-positive sample is refused with the named reason |
| `tests/OpdSimulator.Data.Tests/ChiSquareTests.cs` | 4 | √n bin rule clamped to 5–20; every sample binned; exponential data not rejected; uniform data rejected against an exponential |
| `tests/OpdSimulator.Data.Tests/PreprocessTests.cs` | 10 | Inter-arrival gap, stage detection by column pair, p_exit counting, computed-column export, bypass counted separately, undefined p_exit when every row bypassed |
| `tests/OpdSimulator.Data.Tests/SessionDateTests.cs` | 17 | Optional `session_date` parsing in five formats, ordering reset at a session boundary, weekend dates flagged not rejected, six-session fixture |
| `tests/OpdSimulator.Data.Tests/TimeParserTests.cs` | 5 | 24-hour, 12-hour with meridiem, Excel day fraction, bare minutes, invalid |
| `tests/OpdSimulator.Data.Tests/FittingTimeUnitTests.cs` | 5 | Minute factors pinned per unit; rate scaling; sample scaling; token parsing; labels |
| `tests/OpdSimulator.Data.Tests/ModeValidatorTests.cs` | 5 | Rate-wise and mean-wise stability warnings do not block |
| `tests/OpdSimulator.Data.Tests/FixtureTests.cs` | 3 | Committed `samples/sample_patients.csv` and `.xlsx` load and validate; `tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx` is rejected row by row |

`FixtureTests` locates the repository by walking up from
`AppContext.BaseDirectory` to the directory containing `OpdSimulator.sln`
(`tests/OpdSimulator.Data.Tests/FixtureTests.cs:14-23`). That is a
runtime-CWD-independent lookup, and it is the reason the tests can assert
against `samples/` without copying those files into the output.

`tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx` is a deliberately malformed workbook: each data
row carries exactly one defect and the test names each
(`:50-60`). It is the negative counterpart to the clean samples.

## 14.4 What CLI tests assert

| File | Tests | Coverage |
|---|---|---|
| `tests/OpdSimulator.Cli.Tests/CliSimulateParamsTests.cs` | 1 | `simulate-params` reproduces the M1 golden values |
| `tests/OpdSimulator.Cli.Tests/CliSimulateNetworkTests.cs` | 7 | Three-stage run, p_exit, verbose pre-run ρ, same-seed identity, start-day resolution, refusal listing, usage errors |
| `tests/OpdSimulator.Cli.Tests/CliSimulateDataNetworkTests.cs` | 3 | Three-stage file fits per stage and runs; unstable stages refused; server-count mismatch is a usage error |
| `tests/OpdSimulator.Cli.Tests/CliDataCommandTests.cs` | 5 | `verify` clean → 0, dirty → 1 with every issue, unknown command → 2, `simulate-data` stable → 0, non-exponential refused cleanly |
| `tests/OpdSimulator.Cli.Tests/CliRefusalTests.cs` | 1 | Unstable configuration exits 1 with **clean stderr** while the file log keeps the stack trace — the two-logger design asserted end to end |
| `tests/OpdSimulator.Cli.Tests/CliTraceTests.cs` | 7 | Golden fixture at `detailed`, RNG rows at `debug`, state columns dropped at `standard`, refusal, output file, help, usage |
| `tests/OpdSimulator.Cli.Tests/Phase8WCliFitUnitTests.cs` | 3 | `--fit-unit hours` scales samples by 60 and states the unit; unknown unit names the choices |
| `tests/OpdSimulator.Cli.Tests/ValidateCommandTests.cs` | 4 | Report written at the given path with the selected model; unknown model and M/G/c-with-general-arrivals refused **without writing a file**; G/G/c is a real validation |

The refusal test is the one that justifies the CLI's second logger: it asserts
that the operator-facing stream is one clean line while the diagnostic detail
survives in `logs/errors-*.log` (§10.4).

## 14.5 What App tests assert

The App suite is organised by delivery phase, and the phase prefix in the file
name is the only grouping. Six themes recur.

### Shell, theme and layout

`Phase1SmokeTests` (6), `Phase3ShellTests` (5), `Phase4ConfigTests` (13),
`Phase4bConfigTests` (5), `Phase8FTests` (7), `Phase8SBufferTests` (3),
`Phase8SLayoutTests` (3): the window title/state, theme tokens resolve,
typography and layout tokens match the contract, three tabs in order with
Simulation default, the 380 px config column plus fill results, the
1100×700 minimum, five config sections plus a footer, scroll buffers, and the
results sequence ordering header → widgets → trace.

### Start gating and parameter resolution

`Phase5dConfigTests` (16), `Phase7CTests` (16), `Phase8EFixTests` (7),
`Phase9PResolutionTests` (20), `Phase9PUnitAxisTests` (7),
`Phase7ATests` (18): the Start block reason names the missing field, a
single-stage network with fitted p_exit = 1 runs while two- and three-stage
networks are still refused, μ provenance decides whether a fit or a typed
value wins, the unit axis converts and round-trips through
`SimulationParameters` in minutes, and exactly one unit selector exists in the
visual tree.

`Phase9PResolutionTests` is the most specific of these: it distinguishes an
unedited covered stage (uses the fit), a μ typed *before* the load (does not
override the fit), a user-edited μ (reaches `ManualServiceRates`), and a label
that reads provenance rather than a sticky flag. Those four cases are the
observable content of `D-242`/`D-243`.

### Charts and widgets

`Phase6c1`–`Phase6c6`, `Phase8MChartTests` (23), `Phase8SBenchmarkTests` (2),
`ResultsPanelBufferTraceTests` (9), `TableSerialAlignmentTests` (8),
`PerformanceMeasuresTests` (13): histogram bins reused from the chi-square
edges rather than recomputed, fitted PDF = density × bin width × n, one
utilisation bar per server across all stages, bar height as a share of the
stage mean with an equal-share reference line, queue series decimated to 2,000
points preserving first/last/min/max, one line per stage, wait-histogram stage
selector, seven results widgets exactly, widget visibility persisting across
restart, missing post-6.4 preference restored to visible, and numeric columns
right-aligned with serial numbers where a table has them.

`Phase6c6Nfr6Tests` asserts that preparing 10,000 queue samples runs off the
calling thread in under 100 ms and is deterministic — the performance contract
as a test.

### Input tab and data analysis

`Phase7DTests` (35), `Phase6c1InputAnalysisTests` (4), `Phase8OTests` (39),
`Phase8Q1Tests` (23, class `HistoricalMetricsTests`), `Phase9CAutoFitTests` (21),
`Phase9ARelevanceTests` (11), `Phase8WFittingUnitTests` (5): preview projection
from the loaded file, invalid-row mapping to zero-based indices, observation
window counting distinct open sessions and excluding weekends, historical
utilisation computed from recorded server counts, auto-fit family selection and
its deterministic repeatability, mode-dependent visibility (strip, comma-list μ,
p_bypass) and per-section relevance.

### Calculation dialog and its sizing

`Phase8NTests` (23, class `Phase8NDialogSizingTests`) is the resize discipline
from `D-169` expressed as a test: minimum width, resizability, long-value
wrapping, and a buttons row that stays right-aligned. The class name — not the
file name — is what a reader should search for.

### Screenshot suites

29 of the 86 App test files are screenshot captures, not behavioural
assertions. They are the files whose name contains `Screenshot`; the 30th such
name is `tests/OpdSimulator.App.Tests/HeadlessScreenshot.cs`, which is the shared helper, not a test. Every
one uses `HeadlessScreenshot.Capture` and writes a PNG.

Each renders a real window through `HeadlessScreenshot.Capture` and writes a
PNG. These are evidence, not gates: they assert the frame is non-null, and the
sizing they exercise is the sizing declared in the control's own XAML
(`D-166`). A screenshot test that set a width at the call site would be
testing a different program, which is the defect that decision records.

## 14.6 Fixtures and their locations

| Fixture | Tracked | Used by | Mechanism |
|---|---|---|---|
| `samples/sample_patients.csv` | yes | `FixtureTests`, manual demo | Located via `OpdSimulator.sln` walk-up |
| `samples/sample_patients.xlsx` | yes | `FixtureTests` | same |
| `samples/sample_multiday.csv` | yes | `SessionDateTests` | `samples/` directory walk-up (`tests/OpdSimulator.Data.Tests/SessionDateTests.cs:298-305`) |
| `samples/sample_3stage_clinic.csv`, `samples/sample_3stage_variable.csv`, `samples/sample_bypass.csv`, `samples/sample_overcapacity.csv` | yes | manual demo and CLI runs | not referenced by a test fixture path |
| `tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx` | yes | `FixtureTests` | same |
| `tests/OpdSimulator.Core.Tests/Fixtures/trace-5-patients.txt` | yes | `TraceRegressionTests` | `None Include="Fixtures/**/*"` copy (`tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:33`) |
| same fixture, linked | no | `CliTraceTests` | `Link="Fixtures\..."` copy (`tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:26-28`) |

The sample files are generated by
`scripts/sample-data-generator/Program.cs`; the Data tests' failure messages
name the script that must be run if a file is missing
(`tests/OpdSimulator.Data.Tests/FixtureTests.cs:29`, `:42`, `:54`).

## 14.7 Coverage gaps observable from the file list

This reference cannot run the suite, so it cannot state a pass rate. What it
can state is which behaviours have no test file, derived from the source
inventory:

| Behaviour | Status in the test tree |
|---|---|
| Token generator | No test, because no production type exists (§9.1) |
| Preset save/load/import/export | No test and no `PresetStore` type; only `WidgetPreferences` is tested (`Phase6c6EmptyStateTests`) |
| In-program guide rendering and its drift guard | No test; the embedded manual is declared in `src/OpdSimulator.App/OpdSimulator.App.csproj:37-39` but no view consumes it |
| Keyboard tab order, focus return, Escape-closes-modal | `ControlsSmokeTests` covers tooltip/automation-name and blur validation; no test drives a full tab traversal |
| Reduced-motion preference | No test |
| Screen-reader live-region announcements | No test |
| CSV export from the GUI | The Data layer's export is tested (`PreprocessTests.Export_WritesComputedColumns`); no App test exercises a UI export |
| Crash-report file content | `CrashReporter` has no direct test; only `CrashReporter_IgnoresAppMenuRegistrarDBusError` exercises the Wayland filter |
| Multi-day GUI run end to end | Session metrics are tested at Core and view-model level; no test drives `MainViewModel` through a multi-day run with a loaded file |

These are absences in the test inventory, not failures. A claim that the
project is "fully tested" is contradicted by the first row of that table.

## 14.8 How to read a failure

Since the suites are named by phase and feature, a failing test name usually
identifies the owning layer:

| Name pattern | Layer | Typical cause |
|---|---|---|
| `Run_*`, `Engine_*` | Core engine | Draw-order change, calendar arithmetic, refusal set |
| `Trace_*`, `Golden*` | Core trace | Row format or level filtering changed; fixture edited |
| `Fit*`, `*Fitter*`, `ChiSquare*` | Data fitting | Parameterisation or likelihood change |
| `Validate*`, `DataValidator*` | Data validation | Rule set change |
| `Cli*` | CLI | Exit code, usage text, logger split |
| `Phase*Tests` | App behaviour | View-model or gate change |
| `Phase*Screenshot*` | App rendering | Layout, theme, or sizing regression |

A golden-file failure deserves special handling: `GoldenLock_DetectsTamperedFixture`
exists precisely so that "update the fixture" cannot be done without noticing
that the fixture was the assertion. Changing `tests/OpdSimulator.Core.Tests/Fixtures/trace-5-patients.txt` to make a
test pass invalidates the guard.

## 14.9 Complete test file index

Every tracked test file, with the number of test attributes it carries. The
four project subtotals are 159 + 114 + 31 + 641 = **945**.

### OpdSimulator.Core.Tests — 159 attributes

| File | Tests |
|---|---|
| `tests/OpdSimulator.Core.Tests/AnalyticalModelsTests.cs` | 7 |
| `tests/OpdSimulator.Core.Tests/ArrivalDistributionTests.cs` | 8 |
| `tests/OpdSimulator.Core.Tests/BypassRoutingTests.cs` | 12 |
| `tests/OpdSimulator.Core.Tests/ClinicCalendarTests.cs` | 7 |
| `tests/OpdSimulator.Core.Tests/DistributionSamplerTests.cs` | 18 |
| `tests/OpdSimulator.Core.Tests/EngineTests.cs` | 21 |
| `tests/OpdSimulator.Core.Tests/EventTests.cs` | 4 |
| `tests/OpdSimulator.Core.Tests/EventTraceTests.cs` | 2 |
| `tests/OpdSimulator.Core.Tests/ExponentialSamplerTests.cs` | 3 |
| `tests/OpdSimulator.Core.Tests/FELTests.cs` | 4 |
| `tests/OpdSimulator.Core.Tests/GeneratedSamplesTests.cs` | 5 |
| `tests/OpdSimulator.Core.Tests/GlobalUsings.cs` | 0 |
| `tests/OpdSimulator.Core.Tests/NetworkTopologyTests.cs` | 10 |
| `tests/OpdSimulator.Core.Tests/PatientTests.cs` | 3 |
| `tests/OpdSimulator.Core.Tests/Phase8T2SessionMetricsTests.cs` | 8 |
| `tests/OpdSimulator.Core.Tests/Phase8TTests.cs` | 15 |
| `tests/OpdSimulator.Core.Tests/QueueTests.cs` | 5 |
| `tests/OpdSimulator.Core.Tests/SeededRandomSourceTests.cs` | 4 |
| `tests/OpdSimulator.Core.Tests/ServerTests.cs` | 6 |
| `tests/OpdSimulator.Core.Tests/StabilityTests.cs` | 4 |
| `tests/OpdSimulator.Core.Tests/StageFamilyDispatchTests.cs` | 6 |
| `tests/OpdSimulator.Core.Tests/TraceRegressionTests.cs` | 7 |

### OpdSimulator.Data.Tests — 114 attributes

| File | Tests |
|---|---|
| `tests/OpdSimulator.Data.Tests/ChiSquareTests.cs` | 4 |
| `tests/OpdSimulator.Data.Tests/DataValidatorTests.cs` | 18 |
| `tests/OpdSimulator.Data.Tests/FittingTests.cs` | 15 |
| `tests/OpdSimulator.Data.Tests/FittingTimeUnitTests.cs` | 5 |
| `tests/OpdSimulator.Data.Tests/FixtureTests.cs` | 3 |
| `tests/OpdSimulator.Data.Tests/GammaFitterTests.cs` | 7 |
| `tests/OpdSimulator.Data.Tests/GeneralDistributionFitterTests.cs` | 13 |
| `tests/OpdSimulator.Data.Tests/GlobalUsings.cs` | 0 |
| `tests/OpdSimulator.Data.Tests/LoaderTests.cs` | 7 |
| `tests/OpdSimulator.Data.Tests/LognormalFitterTests.cs` | 5 |
| `tests/OpdSimulator.Data.Tests/ModeValidatorTests.cs` | 5 |
| `tests/OpdSimulator.Data.Tests/PreprocessTests.cs` | 10 |
| `tests/OpdSimulator.Data.Tests/SessionDateTests.cs` | 17 |
| `tests/OpdSimulator.Data.Tests/TimeParserTests.cs` | 5 |

### OpdSimulator.Cli.Tests — 31 attributes

| File | Tests |
|---|---|
| `tests/OpdSimulator.Cli.Tests/CliDataCommandTests.cs` | 5 |
| `tests/OpdSimulator.Cli.Tests/CliRefusalTests.cs` | 1 |
| `tests/OpdSimulator.Cli.Tests/CliSimulateDataNetworkTests.cs` | 3 |
| `tests/OpdSimulator.Cli.Tests/CliSimulateNetworkTests.cs` | 7 |
| `tests/OpdSimulator.Cli.Tests/CliSimulateParamsTests.cs` | 1 |
| `tests/OpdSimulator.Cli.Tests/CliTraceTests.cs` | 7 |
| `tests/OpdSimulator.Cli.Tests/CollectionBehavior.cs` | 0 |
| `tests/OpdSimulator.Cli.Tests/GlobalUsings.cs` | 0 |
| `tests/OpdSimulator.Cli.Tests/Phase8WCliFitUnitTests.cs` | 3 |
| `tests/OpdSimulator.Cli.Tests/ValidateCommandTests.cs` | 4 |

### OpdSimulator.App.Tests — 641 attributes

| File | Tests |
|---|---|
| `tests/OpdSimulator.App.Tests/BypassCoordinatorTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/ControlsDemoScreenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/ControlsSmokeTests.cs` | 11 |
| `tests/OpdSimulator.App.Tests/DataPreviewInvalidRowTests.cs` | 3 |
| `tests/OpdSimulator.App.Tests/GlobalUsings.cs` | 0 |
| `tests/OpdSimulator.App.Tests/HeadlessScreenshot.cs` | 0 |
| `tests/OpdSimulator.App.Tests/PerformanceMeasuresTests.cs` | 13 |
| `tests/OpdSimulator.App.Tests/Phase1Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase1SmokeTests.cs` | 6 |
| `tests/OpdSimulator.App.Tests/Phase3Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase3ShellTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase4ConfigTests.cs` | 13 |
| `tests/OpdSimulator.App.Tests/Phase4bConfigTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase5RunFlowTests.cs` | 9 |
| `tests/OpdSimulator.App.Tests/Phase5Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase5cFixesTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/Phase5cScreenshot.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase5dConfigTests.cs` | 16 |
| `tests/OpdSimulator.App.Tests/Phase5dScreenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c1InputAnalysisTests.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase6c1Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c2HistogramTests.cs` | 10 |
| `tests/OpdSimulator.App.Tests/Phase6c2Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c3ChiSquareTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase6c3Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c4Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c4UtilisationTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase6c5ChartTests.cs` | 6 |
| `tests/OpdSimulator.App.Tests/Phase6c5Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c6EmptyStateTests.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase6c6Nfr6Tests.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase6c6Screenshots.cs` | 3 |
| `tests/OpdSimulator.App.Tests/Phase6c6WidgetSelectorTests.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase7ATests.cs` | 16 |
| `tests/OpdSimulator.App.Tests/Phase7BTests.cs` | 18 |
| `tests/OpdSimulator.App.Tests/Phase7CTests.cs` | 16 |
| `tests/OpdSimulator.App.Tests/Phase7DScreenshots.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase7DTests.cs` | 35 |
| `tests/OpdSimulator.App.Tests/Phase8BVerificationTests.cs` | 14 |
| `tests/OpdSimulator.App.Tests/Phase8CValidationTests.cs` | 15 |
| `tests/OpdSimulator.App.Tests/Phase8DScreenshots.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase8DTests.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase8EFixTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/Phase8EScreenshots.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase8FScreenshots.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase8FTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/Phase8JScreenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase8JTests.cs` | 9 |
| `tests/OpdSimulator.App.Tests/Phase8KScreenshots.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase8KTests.cs` | 41 |
| `tests/OpdSimulator.App.Tests/Phase8LScreenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase8LTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase8MChartTests.cs` | 23 |
| `tests/OpdSimulator.App.Tests/Phase8MScreenshots.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase8NTests.cs` | 23 |
| `tests/OpdSimulator.App.Tests/Phase8OScreenshots.cs` | 6 |
| `tests/OpdSimulator.App.Tests/Phase8OTests.cs` | 39 |
| `tests/OpdSimulator.App.Tests/Phase8Q1Screenshot.cs` | 4 |
| `tests/OpdSimulator.App.Tests/Phase8Q1Tests.cs` | 23 |
| `tests/OpdSimulator.App.Tests/Phase8Q3Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase8Q5Screenshot.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase8RScreenshots.cs` | 3 |
| `tests/OpdSimulator.App.Tests/Phase8RTests.cs` | 29 |
| `tests/OpdSimulator.App.Tests/Phase8SBenchmarkTests.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase8SBufferTests.cs` | 3 |
| `tests/OpdSimulator.App.Tests/Phase8SLayoutTests.cs` | 3 |
| `tests/OpdSimulator.App.Tests/Phase8SScreenshots.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase8T1CaptionTests.cs` | 9 |
| `tests/OpdSimulator.App.Tests/Phase8T2SessionTotalsTests.cs` | 6 |
| `tests/OpdSimulator.App.Tests/Phase8T3QueueSessionTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/Phase8T4TraceTableTests.cs` | 6 |
| `tests/OpdSimulator.App.Tests/Phase8VGeneralArrivalTests.cs` | 10 |
| `tests/OpdSimulator.App.Tests/Phase8WFittingUnitTests.cs` | 5 |
| `tests/OpdSimulator.App.Tests/Phase8XTests.cs` | 3 |
| `tests/OpdSimulator.App.Tests/Phase9ARelevanceTests.cs` | 11 |
| `tests/OpdSimulator.App.Tests/Phase9AScreenshots.cs` | 2 |
| `tests/OpdSimulator.App.Tests/Phase9CAutoFitTests.cs` | 21 |
| `tests/OpdSimulator.App.Tests/Phase9CScreenshots.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase9PResolutionTests.cs` | 20 |
| `tests/OpdSimulator.App.Tests/Phase9PScreenshots.cs` | 1 |
| `tests/OpdSimulator.App.Tests/Phase9PUnitAxisTests.cs` | 7 |
| `tests/OpdSimulator.App.Tests/ResultsPanelBufferTraceTests.cs` | 9 |
| `tests/OpdSimulator.App.Tests/TableSerialAlignmentTests.cs` | 8 |
| `tests/OpdSimulator.App.Tests/TestAppBuilder.cs` | 0 |
| `tests/OpdSimulator.App.Tests/TestParallelization.cs` | 0 |
| `tests/OpdSimulator.App.Tests/TestStageFamilies.cs` | 0 |
