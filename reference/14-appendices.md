# Section 15 — Appendices

## 15.1 How this reference was produced

Every statement in sections 1–14 is derived from permitted, non-markdown
source. The method was:

1. **Inventory first.** `git ls-files` was read to fix the file set, then every
   `.csproj`, the `.sln`, and `global.json`. Two kinds of evidence outside the tracked tree
   were also used and are named where they appear: the restore output
   `obj/project.assets.json` (§3.6, §3.8) and the `build/*.targets` files that
   output points at (§3.7).
2. **Reverse dependency order.** `OpdSimulator.Core` → `OpdSimulator.Data` →
   `OpdSimulator.Cli` → `OpdSimulator.App` → `tests/`. Each project's §6
   subsection was written immediately after reading it, so a claim could not
   drift from the code it described.
3. **Citation of the declaration, not the memory.** Line numbers were taken
   from `grep -n` / `sed -n` against the working tree at the time of writing.
   Where a range is given, it is inclusive.
4. **No forbidden source.** No `*.md` file, no `docs/`, no agent output and no
   `/tmp/**` file was opened. Statements that would have needed those are
   marked `UNDERIVED` in §15.C instead of being filled in.
5. **Diagrams cite their nodes.** Every Mermaid participant or node that names
   a type, method or file carries the `path:line` of the declaration it stands
   for. An edge that asserts a distinct call carries its own citation; an edge
   that is only a branch label (for example `clean` / `issues`) inherits the
   cited decision point in the node it leaves.

A consequence worth stating: identifiers such as `FR-SIM-6`, `D-191` and
`AGENTS §12.3` appear **only** where a source comment cites them. The
requirement text they refer to is not in an allowed file, so this reference
quotes the code's behaviour and reports the identifier as the code's own
cross-reference, never as the requirement's wording.

## 15.A Inventory

### By project

| Project | Files (.cs) | Lines | Kind |
|---|---|---|---|
| `src/OpdSimulator.Core` | 45 | 4,956 | class library |
| `src/OpdSimulator.Data` | 34 | 2,536 | class library |
| `src/OpdSimulator.Cli` | 10 | 1,967 | console executable |
| `src/OpdSimulator.App` | 69 | 16,148 | Avalonia desktop executable |
| `scripts/sample-data-generator` | 1 | 153 | standalone console project, not in the solution |
| **production total** | **159** | **25,760** | |
| `tests/OpdSimulator.Core.Tests` | 22 | — | xUnit |
| `tests/OpdSimulator.Data.Tests` | 14 | — | xUnit |
| `tests/OpdSimulator.Cli.Tests` | 10 | — | xUnit |
| `tests/OpdSimulator.App.Tests` | 86 | — | xUnit + Avalonia headless |
| **test total** | **132** | — | |

### By folder

| Folder | Files | Lines |
|---|---|---|
| `src/OpdSimulator.App/ViewModels` | 15 | 8,520 |
| `src/OpdSimulator.App/Services` | 20 | 4,471 |
| `src/OpdSimulator.App/Controls` | 15 | 1,938 |
| `src/OpdSimulator.App/Models` | 9 | 572 |
| `src/OpdSimulator.App/Views` | 7 | 395 |
| `src/OpdSimulator.App/` (root: `Program.cs`, `App.axaml.cs`, `CourseInfo.cs`) | 3 | 252 |
| `src/OpdSimulator.Core/Engine` | 6 | 1,948 |
| `src/OpdSimulator.Core/Distributions` | 15 | 972 |
| `src/OpdSimulator.Core/Stages` | 3 | 668 |
| `src/OpdSimulator.Core/Trace` | 9 | 429 |
| `src/OpdSimulator.Core/Analytics` | 1 | 249 |
| `src/OpdSimulator.Core/Calendar` | 2 | 222 |
| `src/OpdSimulator.Core/Servers` | 4 | 178 |
| `src/OpdSimulator.Core/Events` | 3 | 137 |
| `src/OpdSimulator.Core/Patients` | 1 | 103 |
| `src/OpdSimulator.Core/Queues` | 1 | 50 |
| `src/OpdSimulator.Data/Fitting` | 15 | 1,326 |
| `src/OpdSimulator.Data/Loaders` | 5 | 238 |
| `src/OpdSimulator.Data/Preprocess` | 8 | 469 |
| `src/OpdSimulator.Data/Validation` | 3 | 326 |
| `src/OpdSimulator.Data/Parameters` | 2 | 86 |
| `src/OpdSimulator.Data/Export` | 1 | 91 |
| `src/OpdSimulator.Cli/Commands` | 9 | 1,747 |
| `src/OpdSimulator.Cli/` (root: `Program.cs`) | 1 | 220 |

### Largest files

| File | Lines |
|---|---|
| `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs` | 3,570 |
| `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs` | 1,326 |
| `src/OpdSimulator.Core/Engine/Engine.cs` | 1,300 |
| `src/OpdSimulator.App/ViewModels/StageRow.cs` | 990 |
| `src/OpdSimulator.App/ViewModels/InputTabViewModel.cs` | 675 |
| `src/OpdSimulator.App/ViewModels/MainViewModel.cs` | 602 |
| `src/OpdSimulator.App/Services/ChartControlBuilder.cs` | 537 |
| `src/OpdSimulator.Core/Stages/NetworkTopology.cs` | 484 |
| `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs` | 481 |
| `src/OpdSimulator.App/Services/SimulationCoordinator.cs` | 449 |
| `src/OpdSimulator.App/Services/AnalyticalValidationService.cs` | 376 |
| `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs` | 360 |

The concentration is visible: three App view models and the engine account for
7,186 lines, roughly 28 % of production code. A reader who understands those
four files understands the program's centre of gravity.

## 15.B Public type index

Every public type declared in `src/`. Line numbers are declaration lines. The
index counts **204** public types: 203 top-level plus the nested `ParsedModel`
declared inside `ModelNotationParser`. This matches
`grep -rnE '^\s*public (sealed |abstract |static |partial |readonly )*(class|record|struct|enum|interface|delegate) ' src`.

### Core (52)

| Type | Kind | Declaration |
|---|---|---|
| `AnalyticalModelFamily` | enum | `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:8` |
| `AnalyticalModelInputs` | record struct | `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:29` |
| `AnalyticalModelResult` | record | `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:49` |
| `AnalyticalModels` | class | `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs:81` |
| `ClinicCalendar` | class | `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:29` |
| `ClinicSession` | record struct | `src/OpdSimulator.Core/Calendar/ClinicSession.cs:31` |
| `DeterministicSampler` | class | `src/OpdSimulator.Core/Distributions/DeterministicSampler.cs:19` |
| `DistributionFamily` | enum | `src/OpdSimulator.Core/Distributions/DistributionFamily.cs:6` |
| `DistributionSamplerFactory` | class | `src/OpdSimulator.Core/Distributions/DistributionSamplerFactory.cs:10` |
| `DistributionSpec` | record | `src/OpdSimulator.Core/Distributions/DistributionSpec.cs:13` |
| `DistributionSpecOperations` | class | `src/OpdSimulator.Core/Distributions/DistributionSpecOperations.cs:25` |
| `ExponentialDistributionSampler` | class | `src/OpdSimulator.Core/Distributions/ExponentialDistributionSampler.cs:12` |
| `ExponentialSampler` | class | `src/OpdSimulator.Core/Distributions/ExponentialSampler.cs:11` |
| `GammaSampler` | class | `src/OpdSimulator.Core/Distributions/GammaSampler.cs:18` |
| `IDistributionSampler` | interface | `src/OpdSimulator.Core/Distributions/IDistributionSampler.cs:17` |
| `IRandomSource` | interface | `src/OpdSimulator.Core/Distributions/IRandomSource.cs:11` |
| `LognormalSampler` | class | `src/OpdSimulator.Core/Distributions/LognormalSampler.cs:21` |
| `MathNetRandomAdapter` | class | `src/OpdSimulator.Core/Distributions/MathNetRandomAdapter.cs:32` |
| `NormalSampler` | class | `src/OpdSimulator.Core/Distributions/NormalSampler.cs:4` |
| `SeededRandomSource` | class | `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:12` |
| `UniformSampler` | class | `src/OpdSimulator.Core/Distributions/UniformSampler.cs:4` |
| `EngineConfig` | class | `src/OpdSimulator.Core/Engine/EngineConfig.cs:14` |
| `Engine` | class | `src/OpdSimulator.Core/Engine/Engine.cs:46` |
| `QueueSample` | record struct | `src/OpdSimulator.Core/Engine/SimulationResult.cs:12` |
| `WaitSample` | record struct | `src/OpdSimulator.Core/Engine/SimulationResult.cs:35` |
| `SimulationResult` | class | `src/OpdSimulator.Core/Engine/SimulationResult.cs:46` |
| `StabilityBand` | enum | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:7` |
| `StabilityClassifier` | class | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:58` |
| `StageMetrics` | record | `src/OpdSimulator.Core/Engine/StageMetrics.cs:14` |
| `UnstableStage` | record | `src/OpdSimulator.Core/Engine/UnstableSystemException.cs:14` |
| `UnstableSystemException` | class | `src/OpdSimulator.Core/Engine/UnstableSystemException.cs:40` |
| `Event` | class | `src/OpdSimulator.Core/Events/Event.cs:15` |
| `EventType` | enum | `src/OpdSimulator.Core/Events/EventType.cs:14` |
| `FEL` | class | `src/OpdSimulator.Core/Events/FEL.cs:14` |
| `Patient` | class | `src/OpdSimulator.Core/Patients/Patient.cs:15` |
| `Queue` | class | `src/OpdSimulator.Core/Queues/Queue.cs:14` |
| `IServerSelectionPolicy` | interface | `src/OpdSimulator.Core/Servers/IServerSelectionPolicy.cs:19` |
| `LowestIdSelection` | class | `src/OpdSimulator.Core/Servers/LowestIdSelection.cs:17` |
| `RandomIdleSelection` | class | `src/OpdSimulator.Core/Servers/RandomIdleSelection.cs:17` |
| `Server` | class | `src/OpdSimulator.Core/Servers/Server.cs:13` |
| `NetworkTopology` | class | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:28` |
| `Stage` | class | `src/OpdSimulator.Core/Stages/Stage.cs:24` |
| `StageSpec` | record | `src/OpdSimulator.Core/Stages/StageSpec.cs:23` |
| `ITraceSink` | interface | `src/OpdSimulator.Core/Trace/ITraceSink.cs:13` |
| `NullTraceSink` | class | `src/OpdSimulator.Core/Trace/NullTraceSink.cs:11` |
| `TextWriterTraceSink` | class | `src/OpdSimulator.Core/Trace/TextWriterTraceSink.cs:14` |
| `TraceClock` | class | `src/OpdSimulator.Core/Trace/TraceClock.cs:15` |
| `TraceEvent` | record | `src/OpdSimulator.Core/Trace/TraceEvent.cs:31` |
| `TraceEventType` | enum | `src/OpdSimulator.Core/Trace/TraceEventType.cs:13` |
| `TraceFormatter` | class | `src/OpdSimulator.Core/Trace/TraceFormatter.cs:29` |
| `TraceLevel` | enum | `src/OpdSimulator.Core/Trace/TraceLevel.cs:16` |
| `TraceRandomSource` | class | `src/OpdSimulator.Core/Trace/TraceRandomSource.cs:27` |

### Data (36)

| Type | Kind | Declaration |
|---|---|---|
| `DataExporter` | class | `src/OpdSimulator.Data/Export/DataExporter.cs:24` |
| `BinSelector` | class | `src/OpdSimulator.Data/Fitting/BinSelector.cs:18` |
| `ChiSquareResult` | record | `src/OpdSimulator.Data/Fitting/ChiSquareResult.cs:14` |
| `ChiSquareTest` | class | `src/OpdSimulator.Data/Fitting/ChiSquareTest.cs:22` |
| `DistributionFitResult` | record | `src/OpdSimulator.Data/Fitting/DistributionFitResult.cs:26` |
| `DistributionFitterFactory` | class | `src/OpdSimulator.Data/Fitting/DistributionFitterFactory.cs:10` |
| `ExponentialFitter` | class | `src/OpdSimulator.Data/Fitting/ExponentialFitter.cs:12` |
| `FittedDistribution` | class | `src/OpdSimulator.Data/Fitting/FittedDistribution.cs:16` |
| `FittingTimeUnit` | enum | `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:14` |
| `FittingTimeUnits` | class | `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:37` |
| `GammaFitter` | class | `src/OpdSimulator.Data/Fitting/GammaFitter.cs:15` |
| `GeneralDistributionFitter` | class | `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs:35` |
| `GeneralFitResult` | record | `src/OpdSimulator.Data/Fitting/GeneralFitResult.cs:13` |
| `IDistributionFitter` | interface | `src/OpdSimulator.Data/Fitting/IDistributionFitter.cs:13` |
| `LognormalFitter` | class | `src/OpdSimulator.Data/Fitting/LognormalFitter.cs:13` |
| `NormalFitter` | class | `src/OpdSimulator.Data/Fitting/NormalFitter.cs:13` |
| `UniformFitter` | class | `src/OpdSimulator.Data/Fitting/UniformFitter.cs:14` |
| `CsvLoader` | class | `src/OpdSimulator.Data/Loaders/CsvLoader.cs:16` |
| `DataLoaderFactory` | class | `src/OpdSimulator.Data/Loaders/DataLoaderFactory.cs:10` |
| `DataSet` | class | `src/OpdSimulator.Data/Loaders/DataSet.cs:12` |
| `ExcelLoader` | class | `src/OpdSimulator.Data/Loaders/ExcelLoader.cs:15` |
| `IDataSource` | interface | `src/OpdSimulator.Data/Loaders/IDataSource.cs:11` |
| `ModeValidator` | class | `src/OpdSimulator.Data/Parameters/ModeValidator.cs:19` |
| `ParameterMode` | enum | `src/OpdSimulator.Data/Parameters/ParameterMode.cs:13` |
| `ClinicStageOrder` | class | `src/OpdSimulator.Data/Preprocess/ClinicStageOrder.cs:16` |
| `InterArrivalCalculator` | class | `src/OpdSimulator.Data/Preprocess/InterArrivalCalculator.cs:12` |
| `PExitCalculator` | class | `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs:29` |
| `PExitResult` | record | `src/OpdSimulator.Data/Preprocess/PExitResult.cs:26` |
| `ServiceTimeCalculator` | class | `src/OpdSimulator.Data/Preprocess/ServiceTimeCalculator.cs:14` |
| `StagePair` | record struct | `src/OpdSimulator.Data/Preprocess/StagePair.cs:9` |
| `StagePairDetector` | class | `src/OpdSimulator.Data/Preprocess/StagePairDetector.cs:15` |
| `StageColumnSet` | record | `src/OpdSimulator.Data/Preprocess/StagePairDetector.cs:65` |
| `TimeParser` | class | `src/OpdSimulator.Data/Preprocess/TimeParser.cs:21` |
| `DataValidationException` | class | `src/OpdSimulator.Data/Validation/DataValidationException.cs:11` |
| `DataValidator` | class | `src/OpdSimulator.Data/Validation/DataValidator.cs:40` |
| `ValidationIssue` | record | `src/OpdSimulator.Data/Validation/ValidationIssue.cs:10` |

### Cli (2)

| Type | Kind | Declaration |
|---|---|---|
| `ValidateCommand` | static class | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:36` |
| `Program` | static class | `src/OpdSimulator.Cli/Program.cs:27` |

`CliShared` and the seven other command classes are `internal static`
(`src/OpdSimulator.Cli/Commands/CliShared.cs:10`, `src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs:12`,
`src/OpdSimulator.Cli/Commands/VerifyCommand.cs:13`, `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:41`, `src/OpdSimulator.Cli/Commands/ExportCommand.cs:12`,
`src/OpdSimulator.Cli/Commands/FitCommand.cs:21`, `src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs:33`, `src/OpdSimulator.Cli/Commands/TraceCommand.cs:32`).
They are documented in §6 but deliberately absent from this public index.

### App (114)

| Type | Kind | Declaration |
|---|---|---|
| `App` | class | `src/OpdSimulator.App/App.axaml.cs:21` |
| `CourseInfo` | static class | `src/OpdSimulator.App/CourseInfo.cs:8` |
| `CalculationsDialog` | class | `src/OpdSimulator.App/Controls/CalculationsDialog.axaml.cs:38` |
| `ChartCard` | class | `src/OpdSimulator.App/Controls/ChartCard.axaml.cs:18` |
| `CollapsibleSection` | class | `src/OpdSimulator.App/Controls/CollapsibleSection.axaml.cs:22` |
| `DataPreviewTable` | class | `src/OpdSimulator.App/Controls/DataPreviewTable.axaml.cs:19` |
| `SortDirection` | enum | `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs:10` |
| `PreviewColumn` | class | `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs:39` |
| `PreviewCell` | class | `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs:72` |
| `PreviewRow` | class | `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs:91` |
| `DropdownField` | class | `src/OpdSimulator.App/Controls/DropdownField.axaml.cs:14` |
| `BannerSeverity` | enum | `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs:9` |
| `ErrorBanner` | class | `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs:28` |
| `InfoIcon` | class | `src/OpdSimulator.App/Controls/InfoIcon.axaml.cs:13` |
| `PinnedFooterBar` | class | `src/OpdSimulator.App/Controls/PinnedFooterBar.axaml.cs:12` |
| `PlaceholderContent` | class | `src/OpdSimulator.App/Controls/PlaceholderContent.axaml.cs:11` |
| `StageRowControl` | class | `src/OpdSimulator.App/Controls/StageRowControl.axaml.cs:18` |
| `ThemedDialogResult` | enum | `src/OpdSimulator.App/Controls/ThemedDialog.axaml.cs:11` |
| `ThemedDialog` | class | `src/OpdSimulator.App/Controls/ThemedDialog.axaml.cs:28` |
| `ThemedToast` | class | `src/OpdSimulator.App/Controls/ThemedToast.axaml.cs:15` |
| `TimeUnitSelector` | class | `src/OpdSimulator.App/Controls/TimeUnitSelector.axaml.cs:19` |
| `ValidatedField` | class | `src/OpdSimulator.App/Controls/ValidatedField.axaml.cs:18` |
| `DataBindingResult` | record | `src/OpdSimulator.App/Models/DataBindingResult.cs:30` |
| `DataSourceMode` | enum | `src/OpdSimulator.App/Models/DataSourceMode.cs:8` |
| `FieldProvenance` | enum | `src/OpdSimulator.App/Models/FieldProvenance.cs:10` |
| `FitReport` | record | `src/OpdSimulator.App/Models/FitReport.cs:13` |
| `MuProvenance` | enum | `src/OpdSimulator.App/Models/MuProvenance.cs:25` |
| `RunMode` | enum | `src/OpdSimulator.App/Models/RunMode.cs:9` |
| `SimulationParameters` | record | `src/OpdSimulator.App/Models/SimulationParameters.cs:29` |
| `LambdaSource` | enum | `src/OpdSimulator.App/Models/SimulationParameters.cs:280` |
| `StageListProvenance` | enum | `src/OpdSimulator.App/Models/StageListProvenance.cs:9` |
| `TimeUnit` | enum | `src/OpdSimulator.App/Models/TimeUnit.cs:16` |
| `TimeUnits` | static class | `src/OpdSimulator.App/Models/TimeUnit.cs:41` |
| `AnalyticalStageMetrics` | record | `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:21` |
| `ComparisonRow` | record | `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:42` |
| `AnalyticalValidationService` | class | `src/OpdSimulator.App/Services/AnalyticalValidationService.cs:71` |
| `StageAutoFit` | record | `src/OpdSimulator.App/Services/AutoFitService.cs:13` |
| `AutoFitReport` | record | `src/OpdSimulator.App/Services/AutoFitService.cs:23` |
| `AutoFitService` | class | `src/OpdSimulator.App/Services/AutoFitService.cs:34` |
| `CalculationRowKind` | enum | `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs:9` |
| `CalculationRow` | record | `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs:39` |
| `CalculationsTextBuilder` | class | `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs:63` |
| `ChartControlBuilder` | class | `src/OpdSimulator.App/Services/ChartControlBuilder.cs:32` |
| `CollectionTraceSink` | class | `src/OpdSimulator.App/Services/CollectionTraceSink.cs:11` |
| `DataAnalyzer` | class | `src/OpdSimulator.App/Services/DataAnalyzer.cs:15` |
| `FitsService` | class | `src/OpdSimulator.App/Services/FitsService.cs:13` |
| `HistoricalStageMetrics` | record | `src/OpdSimulator.App/Services/HistoricalMetricsService.cs:32` |
| `HistoricalOperatingBasis` | enum | `src/OpdSimulator.App/Services/HistoricalMetricsService.cs:88` |
| `HistoricalMetricsService` | class | `src/OpdSimulator.App/Services/HistoricalMetricsService.cs:131` |
| `IInputChartData` | interface | `src/OpdSimulator.App/Services/InputAnalysisService.cs:12` |
| `HistogramChartData` | record | `src/OpdSimulator.App/Services/InputAnalysisService.cs:38` |
| `ChiSquareChartData` | record | `src/OpdSimulator.App/Services/InputAnalysisService.cs:58` |
| `StageServiceFamily` | record | `src/OpdSimulator.App/Services/InputAnalysisService.cs:87` |
| `DataFitCaption` | record | `src/OpdSimulator.App/Services/InputAnalysisService.cs:97` |
| `DataFitCaptions` | record | `src/OpdSimulator.App/Services/InputAnalysisService.cs:109` |
| `InputAnalysisService` | class | `src/OpdSimulator.App/Services/InputAnalysisService.cs:126` |
| `ModelNotationParser` | class | `src/OpdSimulator.App/Services/ModelNotationParser.cs:12` |
| `ParsedModel` | record | `src/OpdSimulator.App/Services/ModelNotationParser.cs:31` |
| `ObservationWindow` | record | `src/OpdSimulator.App/Services/ObservationWindowService.cs:17` |
| `ObservationWindowSelection` | enum | `src/OpdSimulator.App/Services/ObservationWindowService.cs:20` |
| `ObservationWindowService` | class | `src/OpdSimulator.App/Services/ObservationWindowService.cs:56` |
| `QueueChartPoint` | record | `src/OpdSimulator.App/Services/QueueLengthChartService.cs:11` |
| `QueueStageSeries` | record | `src/OpdSimulator.App/Services/QueueLengthChartService.cs:18` |
| `QueueLengthChartData` | record | `src/OpdSimulator.App/Services/QueueLengthChartService.cs:37` |
| `QueueLengthChartService` | class | `src/OpdSimulator.App/Services/QueueLengthChartService.cs:78` |
| `RunOutcome` | record | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:22` |
| `SimulationCoordinator` | class | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:67` |
| `VerificationReport` | record | `src/OpdSimulator.App/Services/SimulationVerificationService.cs:19` |
| `SimulationVerificationService` | class | `src/OpdSimulator.App/Services/SimulationVerificationService.cs:68` |
| `StabilityBandPalette` | class | `src/OpdSimulator.App/Services/StabilityBandPalette.cs:29` |
| `StageColourPalette` | class | `src/OpdSimulator.App/Services/StageColourPalette.cs:32` |
| `UtilisationBarRow` | record | `src/OpdSimulator.App/Services/UtilisationChartService.cs:15` |
| `UtilisationStageReference` | record | `src/OpdSimulator.App/Services/UtilisationChartService.cs:55` |
| `UtilisationChartData` | record | `src/OpdSimulator.App/Services/UtilisationChartService.cs:74` |
| `UtilisationChartService` | class | `src/OpdSimulator.App/Services/UtilisationChartService.cs:93` |
| `WaitHistogramData` | record | `src/OpdSimulator.App/Services/WaitHistogramService.cs:15` |
| `WaitHistogramService` | class | `src/OpdSimulator.App/Services/WaitHistogramService.cs:40` |
| `WidgetPreferences` | class | `src/OpdSimulator.App/Services/WidgetPreferences.cs:11` |
| `AnalyticalValidationViewModel` | class | `src/OpdSimulator.App/ViewModels/AnalyticalValidationViewModel.cs:30` |
| `ConfigFieldViewModel` | class | `src/OpdSimulator.App/ViewModels/ConfigFieldViewModel.cs:12` |
| `ConfigPanelViewModel` | class | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:27` |
| `DiagnosticDurationPreset` | enum | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:3562` |
| `ControlsDemoViewModel` | class | `src/OpdSimulator.App/ViewModels/ControlsDemoViewModel.cs:17` |
| `HistoricalServerCountRow` | class | `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs:30` |
| `HistoricalMetricsViewModel` | class | `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs:120` |
| `HistoricalStageRow` | class | `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs:190` |
| `InputAnalysisChartViewModel` | class | `src/OpdSimulator.App/ViewModels/InputAnalysisChartViewModel.cs:16` |
| `InputAnalysisViewModel` | class | `src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs:27` |
| `InputPreviewViewModel` | class | `src/OpdSimulator.App/ViewModels/InputPreviewViewModel.cs:26` |
| `InputTabViewModel` | class | `src/OpdSimulator.App/ViewModels/InputTabViewModel.cs:29` |
| `MainViewModel` | class | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:21` |
| `MetricRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:18` |
| `StageMetricRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:29` |
| `BacklogDrainRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:55` |
| `SessionTotalRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:76` |
| `TraceRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:100` |
| `StabilityRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:127` |
| `StageLegendItem` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:141` |
| `ChiSquareRow` | record | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:148` |
| `ResultsPanelViewModel` | class | `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:167` |
| `VerificationChartViewModel` | class | `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs:22` |
| `SimulationVerificationViewModel` | class | `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs:59` |
| `StageRow` | class | `src/OpdSimulator.App/ViewModels/StageRow.cs:24` |
| `ModelAutoFitRequestedEventArgs` | record | `src/OpdSimulator.App/ViewModels/StageRow.cs:982` |
| `ToastItem` | record | `src/OpdSimulator.App/ViewModels/ToastItem.cs:9` |
| `WelcomeCardViewModel` | class | `src/OpdSimulator.App/ViewModels/WelcomeCardViewModel.cs:13` |
| `ConfigPanelValidation` | class | `src/OpdSimulator.App/Views/ConfigPanel.axaml.cs:18` |
| `ConfigPanel` | class | `src/OpdSimulator.App/Views/ConfigPanel.axaml.cs:41` |
| `ControlsDemo` | class | `src/OpdSimulator.App/Views/ControlsDemo.axaml.cs:12` |
| `InputAnalysisView` | class | `src/OpdSimulator.App/Views/InputAnalysisView.axaml.cs:10` |
| `InputTab` | class | `src/OpdSimulator.App/Views/InputTab.axaml.cs:10` |
| `MainWindow` | class | `src/OpdSimulator.App/Views/MainWindow.axaml.cs:15` |
| `ResultsPanel` | class | `src/OpdSimulator.App/Views/ResultsPanel.axaml.cs:11` |
| `WelcomeCard` | class | `src/OpdSimulator.App/Views/WelcomeCard.axaml.cs:10` |

## 15.C UNDERIVED register

The following are stated as unknown rather than guessed. Each names what would
be needed to establish it. This list is the honest boundary of the reference.

| Claim | Why `UNDERIVED` | What would establish it |
|---|---|---|
| Why any given `D-xxx` decision was made, as opposed to what it does | The rationale lives in a decision log, not in code; source comments state the rule and sometimes the consequence, never the rejected alternatives | The decision log (`DECISIONS.md`) |
| Requirement wording behind `FR-*` identifiers | Code cites identifiers; the statements are in a requirements document | The PRD / requirements document |
| Which phase delivered what, and whether a phase was accepted | Phase prefixes exist in test and type names (`Phase8K`, `Phase9P`), but scope and acceptance are project records | Progress log / phase plan |
| Whether the test suite currently passes, and with what warnings | Requires executing `dotnet test`; this reference only read source. No build was run as part of producing it | `dotnet test` output on the pinned SDK |
| Measured performance (throughput, 10,000-row render time in practice) | Tests assert budgets; measured numbers on a given machine are runtime facts | A benchmark run |
| Team roles, authorship per file, review history | Git history is outside the allowed sources; the code does not record authorship | `git log` / repository hosting |
| Demo script, sample-click sequence and any pre-recorded fallback | Procedural, not code | Launch/demo documentation |
| Preset storage format, schema version, import/export | No `PresetStore`, no preset model, no JSON serializer call for presets exists in `src/`. `WidgetPreferences` is the only persisted state | A future implementation, or design docs |
| Token generation and estimated waits | No token type exists; the shell has three tabs, none of them a token generator (`src/OpdSimulator.App/Views/MainWindow.axaml:27-31`) | A future implementation |
| In-program guide rendering | The manual is embedded (`src/OpdSimulator.App/OpdSimulator.App.csproj:37-39`) but no code reads the resource; the Help tab shows `PlaceholderContent` (`src/OpdSimulator.App/Views/MainWindow.axaml:96-97`) | A view that loads the resource |
| Deployment targets, installer, supported OS matrix | No packaging project, workflow, or manifest in the tracked tree | Release engineering |
| Intended user population and clinic realism of the parameters | Defaults are constants; their provenance is a domain judgement | Domain documentation |
| Licence of the repository as a whole | Individual package licences are knowable; the project's own licence file was not read (not an allowed source) | `LICENSE` |

## 15.D Known inconsistencies recorded in this reference

These were found while reading and are reported rather than fixed (the task
forbids source changes). Each is a maintenance hazard, not necessarily a bug.

| # | Inconsistency | Evidence |
|---|---|---|
| 1 | Usage text lists 7 CLI verbs; the dispatcher handles 8 — `validate` is undocumented in `GlobalUsage` | `src/OpdSimulator.Cli/Program.cs:29-41` vs `:95-106` |
| 2 | `MainViewModel.ApplyVerification`'s comment says every stage samples exponentially; the code applies per-stage families | `src/OpdSimulator.App/ViewModels/MainViewModel.cs:463-466` vs `:479-485`; `src/OpdSimulator.Core/Engine/Engine.cs:304-306` |
| 3 | `appsettings.template.json` describes logging and defaults that no code reads, and disagrees with the code's levels and sinks | `appsettings.template.json:2-32`; `src/OpdSimulator.App/Program.cs:47-67` |
| 4 | Crash-report `simulationState` is documented as populated by the coordinator but has no such caller | `src/OpdSimulator.App/Services/CrashReporter.cs:23-26` vs the only call sites in `src/OpdSimulator.App/App.axaml.cs:27-65` |
| 5 | Session length 165 minutes is defined twice — once in the calendar, once in the data layer's fitting unit | `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:35-38`; `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs:40` |
| 6 | Two exponential samplers exist with overlapping purpose | `src/OpdSimulator.Core/Distributions/ExponentialSampler.cs:11`; `src/OpdSimulator.Core/Distributions/ExponentialDistributionSampler.cs:12` |
| 7 | The shipped shell has three tabs; the documented tab set in the repository's own guidance names four including Token Generator | `src/OpdSimulator.App/Views/MainWindow.axaml:27-31` |
| 8 | `docs/USER_MANUAL.md` is embedded as a build input but never consumed at runtime | `src/OpdSimulator.App/OpdSimulator.App.csproj:37-39`; `src/OpdSimulator.App/Views/MainWindow.axaml:96-97` |

Items 2, 3, 4 and 8 are drift between a comment or build input and the code
beside it. They are listed so a reader does not treat the comment as the
specification.

## 15.E Self-assessment

This block is the reference's own coverage statement. Fractions are computed
from the inventories above, not estimated.

### What was read

| Surface | Count | Read in full | Fraction |
|---|---|---|---|
| Production `.cs` files (`src/` + `scripts/`) | 159 | 159 | 159/159 = 1.00 |
| Project/build files (`.sln`, `.csproj`, `global.json`, template JSON) | 11 | 11 | 11/11 = 1.00 |
| Test `.cs` files (`tests/`) | 132 | 132 (inventory, class names, test method names, harness files in full) | 132/132 = 1.00 for the inventory; test **bodies** were not read line by line |
| Markdown and `docs/` | — | 0 by instruction | excluded by design |

"Read in full" for production files means every line was passed through the
reading step; for tests it means every file was opened for its declarations and
names, while assertion bodies were sampled rather than quoted. §14 therefore
describes what the suites assert at the level of test names and harness code,
and says so.

### What was written

| Section | File | Status |
|---|---|---|
| 1–2 | `01-executive.md` | complete |
| 3 | `02-packages.md` | complete |
| 4 | `03-entry-startup.md` | complete |
| 5 | `04-user-journey.md` | complete |
| 6 | `05a`–`05d` | complete |
| 7 | `06-dataflow.md` | complete |
| 8 | `07-control-concurrency.md` | complete |
| 9 | `08-domain.md` | complete |
| 10 | `09-errors-observability.md` | complete |
| 11 | `10-config-env.md` | complete |
| 12 | `11-glossary.md` | complete |
| 13 | `12-decisions.md` | complete |
| 14 | `13-tests.md` | complete |
| 15 | `14-appendices.md` | this file |

### Traceability floors

| Requirement | Target | Actual |
|---|---|---|
| Every non-test `.cs` file appears in §6 | 159/159 | 159/159 (Core 45, Data 34, CLI 9 + `Program.cs`, App 69, script 1) |
| Every public type appears in §6 and §15.B | 204/204 | 204/204 |
| Every NuGet package has a code citation | 133 packages = 17 direct + 44 named transitive + 72 leaves | §3.1–§3.5 cite the declaring `.csproj` line; §3.6 and §3.8 cite the `project.assets.json` dependency edge for every named row; the 72-leaf set is bounded by the `NETStandard.Library/1.6.1` block at `tests/OpdSimulator.App.Tests/obj/project.assets.json:915-963` |
| Every diagram node/edge that names code carries a citation | all | every code-naming node in §1, §4, §6, §7, §8 carries `path:line`; call-asserting edges carry their own (for example `03-entry-startup.md:35-48`), branch labels inherit the decision node |

### Confidence by section

| Section | Confidence | Reason |
|---|---|---|
| §2 project map | high | read directly from `.sln` and `.csproj` |
| §3 packages | high | read from `project.assets.json` |
| §4 startup | high | entry points read in full |
| §5 user journey | medium-high | derived from XAML + view models; no run was performed |
| §6 modules | high | every file read; declarations cited |
| §7 dataflow | high | pipeline methods read in order |
| §8 control/concurrency | high | loop and every `Task.Run`/`Post` site read |
| §9 domain | high | domain types and formulas read; domain *intent* marked `UNDERIVED` |
| §10 errors | high | handlers, sinks and exit codes read |
| §11 config | high | every path and constant read; absence of env vars verified by search |
| §12 glossary | high | definitions taken from the cited declarations |
| §13 decisions | medium | only what the code enforces; rationale and alternatives are `UNDERIVED` |
| §14 tests | medium-high | inventory exact; assertion detail from names and harness code |
| §15 appendices | high | generated from `git ls-files` and `grep` |

### The honest summary

- **Complete and verifiable:** the file inventory, the project graph, the
  package set, the entry points, the event loop, the routing and calendar
  rules, the metric definitions, the error and logging surfaces, and the public
  type list. Every one of these can be re-derived from the cited lines.
- **Complete but interpretive:** the user journey (§5) and the decision
  register (§13). They describe what the code does, in an order and grouping
  the code does not itself state.
- **Deliberately absent:** requirement text, decision rationale, phase history,
  measured performance, test results, and any feature that exists only in
  planning (presets, tokens, guide rendering). Marked `UNDERIVED` in §15.C.

No statement in this reference should be read as "the project intended X"
unless a source comment says so. Everything else is "the code does X, here".
