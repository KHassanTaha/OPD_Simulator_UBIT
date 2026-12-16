# Section 6b — Module Reference: `OpdSimulator.Data`

`OpdSimulator.Data` has **34 tracked `.cs` files** and 2,536 lines. It depends
on `OpdSimulator.Core` (for `DistributionSpec`, `ParameterMode` consumers and
sample types) and on CsvHelper, ClosedXML and MathNet.Numerics (§3). It
contains no UI code and no simulation loop.

Every file in the project appears below.

---

## 6b.1 `Loaders/` — bytes to a `DataSet`

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.Data/Loaders/DataSet.cs` | `DataSet` | `:12` | In-memory table: source path, load time, columns, rows |
| `src/OpdSimulator.Data/Loaders/IDataSource.cs` | `IDataSource` | `:11` | `FormatName` / `CanHandle` / `Load` contract |
| `src/OpdSimulator.Data/Loaders/CsvLoader.cs` | `CsvLoader` | `:16` | CSV via CsvHelper |
| `src/OpdSimulator.Data/Loaders/ExcelLoader.cs` | `ExcelLoader` | `:15` | First worksheet of an `.xlsx` via ClosedXML |
| `src/OpdSimulator.Data/Loaders/DataLoaderFactory.cs` | `DataLoaderFactory` | `:10` | Extension-based loader choice |

`DataSet` is stringly typed on purpose (`IReadOnlyList<IReadOnlyDictionary<string,string>>`, `:43`).
Every value keeps the text the file contained; parsing is a later,
per-column decision made by the preprocess calculators. That is what lets the
validator report the *original* cell text in a `ValidationIssue`.

The row count is derived, not stored (`:46`), so it cannot disagree with the
list. `SourcePath` (`:34`) is preserved because later stages (fit reports,
the GUI's "reselect data" message) need to name the file the user chose.

`CsvLoader.Load` at `:26` and `ExcelLoader.Load` at `:25` are the only two
readers; `DataLoaderFactory.Create` at `:25` is the only place the extension
is inspected. `CanHandle` (`src/OpdSimulator.Data/Loaders/CsvLoader.cs:22`, `src/OpdSimulator.Data/Loaders/ExcelLoader.cs:21`) makes the
matching explicit rather than leaving it as a `switch` on a string.

`ExcelLoader` reads **only the first worksheet**; this is the documented
contract, not an accident of the implementation.

---

## 6b.2 `Preprocess/` — columns to rates and probabilities

### `src/OpdSimulator.Data/Preprocess/ClinicStageOrder.cs` (37 lines)

The canonical clinic flow is a static list: Reception → Screening → Doctor
(`:21`). `FlowIndex(string)` (`:30`) maps a column prefix to its position, so
the rest of the system can order detected stages by clinic flow rather than
by column order in the file. A file with columns in a different order still
produces the same network.

### `src/OpdSimulator.Data/Preprocess/StagePairDetector.cs` (68 lines) and `src/OpdSimulator.Data/Preprocess/StagePair.cs` (9 lines)

`StagePairDetector` (`:15`) scans headers for `<stage>_start` / `<stage>_end`
pairs and returns `StageColumnSet` (`:65`). `StagePair` (`:9`) is the pair
itself. Detection is header-driven: a file with `reception_start` and
`screening_start` but no doctor columns yields two stages, and the GUI
surfaces that as a stage-count mismatch rather than inventing a third.

### `src/OpdSimulator.Data/Preprocess/InterArrivalCalculator.cs` (32 lines)

`InterArrivalCalculator` (`:12`) turns arrival times into inter-arrival
times. It is the smallest calculator because it does no session logic: the
App's `DataAnalyzer` deliberately wraps it with a within-session filter
(`src/OpdSimulator.App/Services/DataAnalyzer.cs:171-200`) so an overnight gap
is not treated as a waiting time.

### `src/OpdSimulator.Data/Preprocess/ServiceTimeCalculator.cs` (52 lines)

`ServiceTimeCalculator` (`:14`) computes per-stage service durations from
`<stage>_start` / `<stage>_end`. A row whose end precedes its start is a data
error, not a negative service time; the validator owns that decision and this
calculator consumes only rows the validator accepted.

### `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs` (124 lines) and `src/OpdSimulator.Data/Preprocess/PExitResult.cs` (32 lines)

`PExitCalculator.Compute(DataSet)` (`:42`) estimates the post-Screening exit
probability from the `departure_stage` column. `ComputeBypassProbability`
(`:114`) estimates the share of patients who never entered Screening, which
is the D-179 bypass input.

`PExitResult` (`:26`) carries the estimate **and the counts behind it** —
numerator/denominator — so a suspicious p_exit can be traced back to rows
rather than taken on faith.

### `src/OpdSimulator.Data/Preprocess/TimeParser.cs` (123 lines)

`TryParse(string, out double minutes)` (`:39`) accepts the wall-clock forms
the sample files use (including Excel day fractions) and returns minutes
since midnight. `TryParseDate` (`:102`) handles the date column used to group
rows into sessions. Both return `bool` rather than throwing, because a dirty
cell is an expected input, not an exceptional condition.

---

## 6b.3 `Validation/` — acceptance rules

### `src/OpdSimulator.Data/Validation/ValidationIssue.cs` (20 lines)

`ValidationIssue` (`:10`) is a row/column/message triple. The message is
user-facing text, not an enum, because the GUI shows it verbatim in the
preview tooltip and the CLI prints every issue.

### `src/OpdSimulator.Data/Validation/DataValidationException.cs` (35 lines)

`DataValidationException` (`:11`) is thrown only by `DataValidator.Validate`
(`:188`), the throwing façade. The non-throwing API returns the issue list
instead. Both exist because the CLI wants a message and the GUI wants a
table; neither wants a partially loaded dataset.

### `src/OpdSimulator.Data/Validation/DataValidator.cs` (274 lines)

The acceptance rules for an uploaded file. The two entry points are:

- `ValidateReturningIssues(DataSet)` (`:48`) — returns every issue, never
  stops at the first; this is what the `verify` CLI prints.
- `Validate(DataSet)` (`:188`) — calls the above and throws
  `DataValidationException` if any issue exists.

The blank-stage rule is the subtle part (`:218-258`): a stage column pair may
be entirely absent, but a pair that exists and is blank on some rows is an
issue. That distinction is what allows a 2-stage file and a 3-stage file to
both be valid while a half-filled 3rd stage is rejected.

---

## 6b.4 `Fitting/` — families, fitting and chi-square

### The fitter contract

`src/OpdSimulator.Data/Fitting/IDistributionFitter.cs` (`:13`) is one family that can be fitted to a
sample. `src/OpdSimulator.Data/Fitting/DistributionFitResult.cs` (`:26`) represents both accepted and
rejected candidates, so a rejected family still appears in the report with its
reason. `src/OpdSimulator.Data/Fitting/FittedDistribution.cs` (`:16`) is the successful fit:
parameters, the MathNet
distribution, CDF and inverse CDF, sample size, log-likelihood and AIC
(`:48-69`). `ParametersText()` (`:75`) is the one place parameter formatting
is decided, so every report and chart label agrees.
`FittedDistribution.FromSpec` (`:111`) rebuilds a fitted distribution from a
persisted spec, which is how a preset can describe a fit without serialising
MathNet objects.

### The fitters

| File | Fitter | Line | Method |
|---|---|---|---|
| `src/OpdSimulator.Data/Fitting/ExponentialFitter.cs` | `ExponentialFitter` | `:12` | MLE |
| `src/OpdSimulator.Data/Fitting/NormalFitter.cs` | `NormalFitter` | `:13` | MLE |
| `src/OpdSimulator.Data/Fitting/LognormalFitter.cs` | `LognormalFitter` | `:13` | MLE on `log(x)` |
| `src/OpdSimulator.Data/Fitting/GammaFitter.cs` | `GammaFitter` | `:15` | Method of moments |
| `src/OpdSimulator.Data/Fitting/UniformFitter.cs` | `UniformFitter` | `:14` | Observed range |
| `src/OpdSimulator.Data/Fitting/DistributionFitterFactory.cs` | `DistributionFitterFactory` | `:10` | Name → fitter |

The Gamma fitter uses method of moments while the others use MLE; that is a
deliberate simplification (the Gamma MLE has no closed form) and is stated in
the type summary. `DistributionFitterFactory` (`:10`) is the single name →
implementation map used by the CLI's `--distribution` flag and by the GUI's
family dropdown.

### `src/OpdSimulator.Data/Fitting/BinSelector.cs` (84 lines)

Chooses the chi-square binning:

- `BinCount(int sampleSize)` (`:25`)
- `EqualProbabilityEdges(binCount, samples, inverseCdf)` (`:36`)
- `ObservedFrequencies(samples, edges)` (`:63`)

Equal-probability bins are used so the expected count per bin is uniform;
that makes the chi-square statistic comparable across families and avoids
empty-tail bins that would inflate the statistic unpredictably.

### `src/OpdSimulator.Data/Fitting/ChiSquareTest.cs` (77 lines) and `src/OpdSimulator.Data/Fitting/ChiSquareResult.cs` (26 lines)

`ChiSquareTest.Run` (`:33`) computes the Pearson statistic, the degrees of
freedom (bins − 1 − fitted parameters) and the p-value. `ChiSquareResult`
(`:14`) carries statistic, df, p-value, α and the verdict. The verdict is
computed once here; the GUI and CLI both read it rather than re-thresholding.

### `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs` (361 lines)

The auto-fit orchestrator. `MinimumSampleCount` (`:47`) is the guard below
which no fit is attempted. `FitBest` (`:93`) evaluates every candidate,
rejects those the chi-square test refuses, and selects the winner by AIC.
`ToSpec` (`:277`) converts the winner into the persisted `DistributionSpec`.

The ordering matters: AIC chooses among *acceptable* fits, it does not
override a failed chi-square. A family that fits beautifully by AIC but fails
the goodness-of-fit test is still rejected, and the report says why.

### `src/OpdSimulator.Data/Fitting/GeneralFitResult.cs` (16 lines)

`GeneralFitResult` (`:13`) is the winner plus every candidate in evaluation
order. Keeping the losers is what lets the Input tab explain a surprising
choice without rerunning the fit.

### `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs` (202 lines)

`FittingTimeUnit` (enum, `:14`) and `FittingTimeUnits` (static, `:37`). The
constants fix the two non-SI units the clinic needs:

- `SessionMinutes = 165.0` (`:40`) — the corrected 165-minute operating
  session
- `DayMinutes = 1440.0` (`:43`)

The conversion helpers (`:53-89`) are the only unit arithmetic in the data
layer. `Label`, `RateLabel`, `RateUnit` and `DefinitionNote` (`:110-152`) keep
the UI's unit text consistent with the arithmetic.

---

## 6b.5 `Parameters/` — rate vs mean

| File | Type | Line | Responsibility |
|---|---|---|---|
| `src/OpdSimulator.Data/Parameters/ParameterMode.cs` | `ParameterMode` (enum) | `:13` | Rate-wise or mean-wise input |
| `src/OpdSimulator.Data/Parameters/ModeValidator.cs` | `ModeValidator` | `:19` | Validate a value in that mode |

`ModeValidator.IsValid(mode, arrival, service, servers, out warning)` (`:30`)
is the one place the "is this a plausible rate/mean for this many servers"
question is answered. It returns a warning string rather than throwing,
because a user is allowed to configure an unstable system and see it fail;
only non-positive or non-finite values are hard errors.

---

## 6b.6 `Export/` — the analysis-ready CSV

`src/OpdSimulator.Data/Export/DataExporter.cs` (92 lines), `DataExporter.ExportToCsv` (`:32`).
The exporter writes the validated dataset plus the computed columns
(`arrival_minutes`, `inter_arrival_minutes`, per-stage start/end/service
minutes) so the file can be opened directly in SPSS. It writes through
`Path.Combine`-safe paths and never mutates the input `DataSet`.

The CLI's `export` verb and the GUI's export action both call this method;
neither re-implements column naming.

---

## 6b.7 File coverage for this project

All 34 tracked files are covered above:

- `Export/` — 1
- `Fitting/` — 15
- `Loaders/` — 5
- `Parameters/` — 2
- `Preprocess/` — 8
- `Validation/` — 3

`git ls-files 'src/OpdSimulator.Data/**/*.cs' | wc -l` = 34.
