# Coverage Matrix

Method: the file list comes from `git ls-files '*.cs'` (291 files). A file is
counted as named in a section when that section's text contains the file's
full repository path; for §6 the test is that the owning project subsection
contains the file's basename. Line counts are `wc -l`, the same command used
in §15.A, so the two documents agree.

## Summary

| Surface | Files | Lines | Documented in §6 | Also named elsewhere | Fraction |
|---|---|---|---|---|---|
| Core | 45 | 4,956 | 45 | 30 | 45/45 = 1.00 |
| Data | 34 | 2,536 | 34 | 19 | 34/34 = 1.00 |
| Cli | 10 | 1,967 | 10 | 10 | 10/10 = 1.00 |
| App | 69 | 16,148 | 69 | 26 | 69/69 = 1.00 |
| scripts | 1 | 153 | 1 | 1 | 1/1 = 1.00 |
| tests | 132 | 29,646 | §14.9 instead | 3 | 132/132 = 1.00 |
| **total** | **291** | | | | |

## Section completeness

| Section | File | Status | Independent check |
|---|---|---|---|
| 1–2 | `01-executive.md` | complete | project graph read from `.sln` + 8 `.csproj` |
| 3 | `02-packages.md` | complete | every direct package cited to its `.csproj` line and to an import site |
| 4 | `03-entry-startup.md` | complete | both `Program.cs` files, `src/OpdSimulator.App/App.axaml.cs`, all CLI verbs |
| 5 | `04-user-journey.md` | complete | XAML + view-model methods; no run performed |
| 6 | `05a`–`05d` | complete | 159/159 non-test files, 204/204 public types |
| 7 | `06-dataflow.md` | complete | pipeline methods read in dependency order |
| 8 | `07-control-concurrency.md` | complete | one loop; every `Task.Run`/`Post` site |
| 9 | `08-domain.md` | complete | domain types and formulas |
| 10 | `09-errors-observability.md` | complete | handlers, sinks, exit codes |
| 11 | `10-config-env.md` | complete | every path and constant; env-var absence verified by search |
| 12 | `11-glossary.md` | complete | one citation per term |
| 13 | `12-decisions.md` | complete, medium confidence | only decisions the code enforces; rationale is `UNDERIVED` |
| 14 | `13-tests.md` | complete | 132/132 files, 945 test attributes |
| 15 | `14-appendices.md` | complete | inventory, 204-type index, `UNDERIVED` register |

## Matrix

`§6` is the project subsection that documents the file. `Other sections` lists
every other section that names the full path. `—` means the file appears only
in its own §6 subsection, which is normal for a DTO, an enum, or a single
formatter: the section that owns it is the only one that needs to name it.

| File | Lines | §6 | Other sections |
|---|---|---|---|
| `scripts/sample-data-generator/Program.cs` | 153 | 6 (script) | 1–2, 3, 4, 11, 14 |
| `src/OpdSimulator.App/App.axaml.cs` | 145 | App | 1–2, 3, 4 |
| `src/OpdSimulator.App/Controls/CalculationsDialog.axaml.cs` | 231 | App | — |
| `src/OpdSimulator.App/Controls/ChartCard.axaml.cs` | 115 | App | — |
| `src/OpdSimulator.App/Controls/CollapsibleSection.axaml.cs` | 246 | App | — |
| `src/OpdSimulator.App/Controls/DataPreviewTable.axaml.cs` | 245 | App | — |
| `src/OpdSimulator.App/Controls/DataPreviewTableModels.cs` | 144 | App | — |
| `src/OpdSimulator.App/Controls/DropdownField.axaml.cs` | 107 | App | — |
| `src/OpdSimulator.App/Controls/ErrorBanner.axaml.cs` | 123 | App | — |
| `src/OpdSimulator.App/Controls/InfoIcon.axaml.cs` | 52 | App | — |
| `src/OpdSimulator.App/Controls/PinnedFooterBar.axaml.cs` | 50 | App | — |
| `src/OpdSimulator.App/Controls/PlaceholderContent.axaml.cs` | 43 | App | 5 |
| `src/OpdSimulator.App/Controls/StageRowControl.axaml.cs` | 27 | App | — |
| `src/OpdSimulator.App/Controls/ThemedDialog.axaml.cs` | 196 | App | — |
| `src/OpdSimulator.App/Controls/ThemedToast.axaml.cs` | 107 | App | — |
| `src/OpdSimulator.App/Controls/TimeUnitSelector.axaml.cs` | 84 | App | — |
| `src/OpdSimulator.App/Controls/ValidatedField.axaml.cs` | 168 | App | — |
| `src/OpdSimulator.App/CourseInfo.cs` | 40 | App | — |
| `src/OpdSimulator.App/Models/DataBindingResult.cs` | 87 | App | 7 |
| `src/OpdSimulator.App/Models/DataSourceMode.cs` | 15 | App | 5, 12 |
| `src/OpdSimulator.App/Models/FieldProvenance.cs` | 20 | App | — |
| `src/OpdSimulator.App/Models/FitReport.cs` | 17 | App | — |
| `src/OpdSimulator.App/Models/MuProvenance.cs` | 35 | App | — |
| `src/OpdSimulator.App/Models/RunMode.cs` | 21 | App | 12 |
| `src/OpdSimulator.App/Models/SimulationParameters.cs` | 287 | App | 7, 9 |
| `src/OpdSimulator.App/Models/StageListProvenance.cs` | 16 | App | — |
| `src/OpdSimulator.App/Models/TimeUnit.cs` | 74 | App | 7, 9 |
| `src/OpdSimulator.App/Program.cs` | 67 | App | 1–2, 3, 4, 10, 11 |
| `src/OpdSimulator.App/Services/AnalyticalValidationService.cs` | 376 | App | 7, 9, 15 |
| `src/OpdSimulator.App/Services/AutoFitService.cs` | 62 | App | — |
| `src/OpdSimulator.App/Services/CalculationsTextBuilder.cs` | 481 | App | 7, 15 |
| `src/OpdSimulator.App/Services/ChartControlBuilder.cs` | 537 | App | 3, 15 |
| `src/OpdSimulator.App/Services/CollectionTraceSink.cs` | 74 | App | 7 |
| `src/OpdSimulator.App/Services/CrashReporter.cs` | 156 | App | 3, 10 |
| `src/OpdSimulator.App/Services/DataAnalyzer.cs` | 200 | App | 5, 7, 12 |
| `src/OpdSimulator.App/Services/FitsService.cs` | 51 | App | 12 |
| `src/OpdSimulator.App/Services/HistoricalMetricsService.cs` | 278 | App | — |
| `src/OpdSimulator.App/Services/InputAnalysisService.cs` | 311 | App | — |
| `src/OpdSimulator.App/Services/ModelNotationParser.cs` | 111 | App | — |
| `src/OpdSimulator.App/Services/ObservationWindowService.cs` | 236 | App | — |
| `src/OpdSimulator.App/Services/QueueLengthChartService.cs` | 278 | App | — |
| `src/OpdSimulator.App/Services/SimulationCoordinator.cs` | 449 | App | 5, 7, 9, 10, 11, 13, 15 |
| `src/OpdSimulator.App/Services/SimulationVerificationService.cs` | 236 | App | 7 |
| `src/OpdSimulator.App/Services/StabilityBandPalette.cs` | 68 | App | — |
| `src/OpdSimulator.App/Services/StageColourPalette.cs` | 131 | App | 3 |
| `src/OpdSimulator.App/Services/UtilisationChartService.cs` | 174 | App | — |
| `src/OpdSimulator.App/Services/WaitHistogramService.cs` | 156 | App | — |
| `src/OpdSimulator.App/Services/WidgetPreferences.cs` | 106 | App | 4, 5, 13 |
| `src/OpdSimulator.App/ViewModels/AnalyticalValidationViewModel.cs` | 282 | App | 3 |
| `src/OpdSimulator.App/ViewModels/ConfigFieldViewModel.cs` | 67 | App | — |
| `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs` | 3570 | App | 5, 13, 15 |
| `src/OpdSimulator.App/ViewModels/ControlsDemoViewModel.cs` | 181 | App | — |
| `src/OpdSimulator.App/ViewModels/HistoricalMetricsViewModel.cs` | 251 | App | — |
| `src/OpdSimulator.App/ViewModels/InputAnalysisChartViewModel.cs` | 35 | App | — |
| `src/OpdSimulator.App/ViewModels/InputAnalysisViewModel.cs` | 166 | App | — |
| `src/OpdSimulator.App/ViewModels/InputPreviewViewModel.cs` | 129 | App | — |
| `src/OpdSimulator.App/ViewModels/InputTabViewModel.cs` | 675 | App | 7, 15 |
| `src/OpdSimulator.App/ViewModels/MainViewModel.cs` | 602 | App | 3, 4, 5, 15 |
| `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs` | 1326 | App | 4, 7, 15 |
| `src/OpdSimulator.App/ViewModels/SimulationVerificationViewModel.cs` | 173 | App | — |
| `src/OpdSimulator.App/ViewModels/StageRow.cs` | 990 | App | 7, 15 |
| `src/OpdSimulator.App/ViewModels/ToastItem.cs` | 28 | App | — |
| `src/OpdSimulator.App/ViewModels/WelcomeCardViewModel.cs` | 45 | App | — |
| `src/OpdSimulator.App/Views/ConfigPanel.axaml.cs` | 175 | App | — |
| `src/OpdSimulator.App/Views/ControlsDemo.axaml.cs` | 46 | App | — |
| `src/OpdSimulator.App/Views/InputAnalysisView.axaml.cs` | 12 | App | — |
| `src/OpdSimulator.App/Views/InputTab.axaml.cs` | 13 | App | — |
| `src/OpdSimulator.App/Views/MainWindow.axaml.cs` | 58 | App | 3, 5 |
| `src/OpdSimulator.App/Views/ResultsPanel.axaml.cs` | 76 | App | — |
| `src/OpdSimulator.App/Views/WelcomeCard.axaml.cs` | 15 | App | — |
| `src/OpdSimulator.Cli/Commands/CliShared.cs` | 71 | Cli | 1–2 |
| `src/OpdSimulator.Cli/Commands/ExportCommand.cs` | 65 | Cli | 4 |
| `src/OpdSimulator.Cli/Commands/FitCommand.cs` | 282 | Cli | 4, 5 |
| `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs` | 267 | Cli | 4, 7 |
| `src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs` | 275 | Cli | 4, 5 |
| `src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs` | 108 | Cli | 4 |
| `src/OpdSimulator.Cli/Commands/TraceCommand.cs` | 244 | Cli | 4, 5 |
| `src/OpdSimulator.Cli/Commands/ValidateCommand.cs` | 358 | Cli | 3, 4, 5 |
| `src/OpdSimulator.Cli/Commands/VerifyCommand.cs` | 77 | Cli | 4, 5, 7 |
| `src/OpdSimulator.Cli/Program.cs` | 220 | Cli | 1–2, 3, 4, 8, 10, 11 |
| `src/OpdSimulator.Core/Analytics/AnalyticalModels.cs` | 249 | Core | 9 |
| `src/OpdSimulator.Core/Calendar/ClinicCalendar.cs` | 192 | Core | 9, 12 |
| `src/OpdSimulator.Core/Calendar/ClinicSession.cs` | 30 | Core | 9, 12 |
| `src/OpdSimulator.Core/Distributions/DeterministicSampler.cs` | 50 | Core | — |
| `src/OpdSimulator.Core/Distributions/DistributionFamily.cs` | 25 | Core | 9 |
| `src/OpdSimulator.Core/Distributions/DistributionSamplerFactory.cs` | 115 | Core | — |
| `src/OpdSimulator.Core/Distributions/DistributionSpec.cs` | 20 | Core | — |
| `src/OpdSimulator.Core/Distributions/DistributionSpecOperations.cs` | 228 | Core | — |
| `src/OpdSimulator.Core/Distributions/ExponentialDistributionSampler.cs` | 55 | Core | — |
| `src/OpdSimulator.Core/Distributions/ExponentialSampler.cs` | 40 | Core | — |
| `src/OpdSimulator.Core/Distributions/GammaSampler.cs` | 60 | Core | 1–2, 3 |
| `src/OpdSimulator.Core/Distributions/IDistributionSampler.cs` | 39 | Core | 3 |
| `src/OpdSimulator.Core/Distributions/IRandomSource.cs` | 23 | Core | — |
| `src/OpdSimulator.Core/Distributions/LognormalSampler.cs` | 65 | Core | 1–2 |
| `src/OpdSimulator.Core/Distributions/MathNetRandomAdapter.cs` | 129 | Core | 1–2, 3 |
| `src/OpdSimulator.Core/Distributions/NormalSampler.cs` | 41 | Core | 1–2 |
| `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs` | 35 | Core | 8, 11 |
| `src/OpdSimulator.Core/Distributions/UniformSampler.cs` | 47 | Core | 1–2 |
| `src/OpdSimulator.Core/Engine/Engine.cs` | 1300 | Core | 1–2, 3, 8, 9, 12, 13, 15 |
| `src/OpdSimulator.Core/Engine/EngineConfig.cs` | 89 | Core | 12 |
| `src/OpdSimulator.Core/Engine/SimulationResult.cs` | 189 | Core | 7, 9, 12 |
| `src/OpdSimulator.Core/Engine/StabilityVerdict.cs` | 123 | Core | 9, 12 |
| `src/OpdSimulator.Core/Engine/StageMetrics.cs` | 144 | Core | 9 |
| `src/OpdSimulator.Core/Engine/UnstableSystemException.cs` | 103 | Core | 9 |
| `src/OpdSimulator.Core/Events/Event.cs` | 61 | Core | 8, 9 |
| `src/OpdSimulator.Core/Events/EventType.cs` | 26 | Core | — |
| `src/OpdSimulator.Core/Events/FEL.cs` | 50 | Core | 1–2, 12 |
| `src/OpdSimulator.Core/Patients/Patient.cs` | 103 | Core | 9 |
| `src/OpdSimulator.Core/Queues/Queue.cs` | 50 | Core | 9, 12 |
| `src/OpdSimulator.Core/Servers/IServerSelectionPolicy.cs` | 27 | Core | — |
| `src/OpdSimulator.Core/Servers/LowestIdSelection.cs` | 21 | Core | — |
| `src/OpdSimulator.Core/Servers/RandomIdleSelection.cs` | 47 | Core | 13 |
| `src/OpdSimulator.Core/Servers/Server.cs` | 83 | Core | 1–2, 9, 12 |
| `src/OpdSimulator.Core/Stages/NetworkTopology.cs` | 484 | Core | 1–2, 8, 9, 12, 13, 15 |
| `src/OpdSimulator.Core/Stages/Stage.cs` | 67 | Core | 1–2, 13 |
| `src/OpdSimulator.Core/Stages/StageSpec.cs` | 117 | Core | 9, 12 |
| `src/OpdSimulator.Core/Trace/ITraceSink.cs` | 24 | Core | — |
| `src/OpdSimulator.Core/Trace/NullTraceSink.cs` | 28 | Core | — |
| `src/OpdSimulator.Core/Trace/TextWriterTraceSink.cs` | 42 | Core | 8 |
| `src/OpdSimulator.Core/Trace/TraceClock.cs` | 38 | Core | 9 |
| `src/OpdSimulator.Core/Trace/TraceEvent.cs` | 80 | Core | — |
| `src/OpdSimulator.Core/Trace/TraceEventType.cs` | 31 | Core | — |
| `src/OpdSimulator.Core/Trace/TraceFormatter.cs` | 88 | Core | — |
| `src/OpdSimulator.Core/Trace/TraceLevel.cs` | 35 | Core | 12 |
| `src/OpdSimulator.Core/Trace/TraceRandomSource.cs` | 63 | Core | 8 |
| `src/OpdSimulator.Data/Export/DataExporter.cs` | 91 | Data | 3 |
| `src/OpdSimulator.Data/Fitting/BinSelector.cs` | 83 | Data | — |
| `src/OpdSimulator.Data/Fitting/ChiSquareResult.cs` | 25 | Data | — |
| `src/OpdSimulator.Data/Fitting/ChiSquareTest.cs` | 76 | Data | 3, 7, 12 |
| `src/OpdSimulator.Data/Fitting/DistributionFitResult.cs` | 34 | Data | — |
| `src/OpdSimulator.Data/Fitting/DistributionFitterFactory.cs` | 40 | Data | 9 |
| `src/OpdSimulator.Data/Fitting/ExponentialFitter.cs` | 33 | Data | — |
| `src/OpdSimulator.Data/Fitting/FittedDistribution.cs` | 246 | Data | 3 |
| `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs` | 201 | Data | 7, 9 |
| `src/OpdSimulator.Data/Fitting/GammaFitter.cs` | 80 | Data | 3 |
| `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs` | 360 | Data | 7, 12, 15 |
| `src/OpdSimulator.Data/Fitting/GeneralFitResult.cs` | 15 | Data | — |
| `src/OpdSimulator.Data/Fitting/IDistributionFitter.cs` | 25 | Data | — |
| `src/OpdSimulator.Data/Fitting/LognormalFitter.cs` | 38 | Data | — |
| `src/OpdSimulator.Data/Fitting/NormalFitter.cs` | 35 | Data | — |
| `src/OpdSimulator.Data/Fitting/UniformFitter.cs` | 35 | Data | — |
| `src/OpdSimulator.Data/Loaders/CsvLoader.cs` | 53 | Data | 1–2, 3, 7 |
| `src/OpdSimulator.Data/Loaders/DataLoaderFactory.cs` | 36 | Data | 3, 7 |
| `src/OpdSimulator.Data/Loaders/DataSet.cs` | 46 | Data | 7 |
| `src/OpdSimulator.Data/Loaders/ExcelLoader.cs` | 73 | Data | 3, 7, 13 |
| `src/OpdSimulator.Data/Loaders/IDataSource.cs` | 30 | Data | 3 |
| `src/OpdSimulator.Data/Parameters/ModeValidator.cs` | 67 | Data | — |
| `src/OpdSimulator.Data/Parameters/ParameterMode.cs` | 19 | Data | — |
| `src/OpdSimulator.Data/Preprocess/ClinicStageOrder.cs` | 36 | Data | 9 |
| `src/OpdSimulator.Data/Preprocess/InterArrivalCalculator.cs` | 31 | Data | 7 |
| `src/OpdSimulator.Data/Preprocess/PExitCalculator.cs` | 123 | Data | 7 |
| `src/OpdSimulator.Data/Preprocess/PExitResult.cs` | 31 | Data | 7 |
| `src/OpdSimulator.Data/Preprocess/ServiceTimeCalculator.cs` | 51 | Data | 7 |
| `src/OpdSimulator.Data/Preprocess/StagePair.cs` | 8 | Data | — |
| `src/OpdSimulator.Data/Preprocess/StagePairDetector.cs` | 67 | Data | — |
| `src/OpdSimulator.Data/Preprocess/TimeParser.cs` | 122 | Data | 7 |
| `src/OpdSimulator.Data/Validation/DataValidationException.cs` | 34 | Data | — |
| `src/OpdSimulator.Data/Validation/DataValidator.cs` | 273 | Data | 7 |
| `src/OpdSimulator.Data/Validation/ValidationIssue.cs` | 19 | Data | — |
| `tests/OpdSimulator.App.Tests/BypassCoordinatorTests.cs` | 162 | §14 | — |
| `tests/OpdSimulator.App.Tests/ControlsDemoScreenshot.cs` | 59 | §14 | — |
| `tests/OpdSimulator.App.Tests/ControlsSmokeTests.cs` | 279 | §14 | — |
| `tests/OpdSimulator.App.Tests/DataPreviewInvalidRowTests.cs` | 245 | §14 | — |
| `tests/OpdSimulator.App.Tests/GlobalUsings.cs` | 2 | §14 | 3 |
| `tests/OpdSimulator.App.Tests/HeadlessScreenshot.cs` | 59 | §14 | — |
| `tests/OpdSimulator.App.Tests/PerformanceMeasuresTests.cs` | 208 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase1Screenshot.cs` | 50 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase1SmokeTests.cs` | 103 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase3Screenshot.cs` | 54 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase3ShellTests.cs` | 109 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase4ConfigTests.cs` | 328 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase4bConfigTests.cs` | 165 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5RunFlowTests.cs` | 270 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5Screenshot.cs` | 74 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5cFixesTests.cs` | 255 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5cScreenshot.cs` | 156 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5dConfigTests.cs` | 323 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase5dScreenshot.cs` | 116 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c1InputAnalysisTests.cs` | 145 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c1Screenshot.cs` | 55 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c2HistogramTests.cs` | 229 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c2Screenshot.cs` | 90 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c3ChiSquareTests.cs` | 122 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c3Screenshot.cs` | 92 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c4Screenshot.cs` | 92 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c4UtilisationTests.cs` | 148 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c5ChartTests.cs` | 229 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c5Screenshot.cs` | 98 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c6EmptyStateTests.cs` | 132 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c6Nfr6Tests.cs` | 95 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c6Screenshots.cs` | 396 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase6c6WidgetSelectorTests.cs` | 83 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase7ATests.cs` | 217 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase7BTests.cs` | 293 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase7CTests.cs` | 302 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase7DScreenshots.cs` | 203 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase7DTests.cs` | 631 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8BVerificationTests.cs` | 583 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8CValidationTests.cs` | 450 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8DScreenshots.cs` | 135 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8DTests.cs` | 50 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8EFixTests.cs` | 318 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8EScreenshots.cs` | 140 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8FScreenshots.cs` | 140 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8FTests.cs` | 361 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8JScreenshot.cs` | 171 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8JTests.cs` | 310 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8KScreenshots.cs` | 399 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8KTests.cs` | 1319 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8LScreenshot.cs` | 220 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8LTests.cs` | 233 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8MChartTests.cs` | 767 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8MScreenshots.cs` | 166 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8NTests.cs` | 1033 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8OScreenshots.cs` | 351 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8OTests.cs` | 1038 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8Q1Screenshot.cs` | 333 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8Q1Tests.cs` | 646 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8Q3Screenshot.cs` | 129 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8Q5Screenshot.cs` | 217 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8RScreenshots.cs` | 256 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8RTests.cs` | 814 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8SBenchmarkTests.cs` | 165 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8SBufferTests.cs` | 199 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8SLayoutTests.cs` | 235 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8SScreenshots.cs` | 371 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8T1CaptionTests.cs` | 281 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8T2SessionTotalsTests.cs` | 212 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8T3QueueSessionTests.cs` | 164 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8T4TraceTableTests.cs` | 294 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8VGeneralArrivalTests.cs` | 408 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8WFittingUnitTests.cs` | 221 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase8XTests.cs` | 109 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9ARelevanceTests.cs` | 378 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9AScreenshots.cs` | 118 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9CAutoFitTests.cs` | 488 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9CScreenshots.cs` | 99 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9PResolutionTests.cs` | 489 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9PScreenshots.cs` | 163 | §14 | — |
| `tests/OpdSimulator.App.Tests/Phase9PUnitAxisTests.cs` | 252 | §14 | — |
| `tests/OpdSimulator.App.Tests/ResultsPanelBufferTraceTests.cs` | 562 | §14 | — |
| `tests/OpdSimulator.App.Tests/TableSerialAlignmentTests.cs` | 575 | §14 | — |
| `tests/OpdSimulator.App.Tests/TestAppBuilder.cs` | 20 | §14 | 3 |
| `tests/OpdSimulator.App.Tests/TestParallelization.cs` | 9 | §14 | — |
| `tests/OpdSimulator.App.Tests/TestStageFamilies.cs` | 34 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliDataCommandTests.cs` | 155 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliRefusalTests.cs` | 64 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliSimulateDataNetworkTests.cs` | 169 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliSimulateNetworkTests.cs` | 170 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliSimulateParamsTests.cs` | 43 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CliTraceTests.cs` | 148 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/CollectionBehavior.cs` | 17 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/GlobalUsings.cs` | 0 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/Phase8WCliFitUnitTests.cs` | 167 | §14 | — |
| `tests/OpdSimulator.Cli.Tests/ValidateCommandTests.cs` | 142 | §14 | — |
| `tests/OpdSimulator.Core.Tests/AnalyticalModelsTests.cs` | 114 | §14 | — |
| `tests/OpdSimulator.Core.Tests/ArrivalDistributionTests.cs` | 164 | §14 | — |
| `tests/OpdSimulator.Core.Tests/BypassRoutingTests.cs` | 383 | §14 | — |
| `tests/OpdSimulator.Core.Tests/ClinicCalendarTests.cs` | 97 | §14 | — |
| `tests/OpdSimulator.Core.Tests/DistributionSamplerTests.cs` | 385 | §14 | — |
| `tests/OpdSimulator.Core.Tests/EngineTests.cs` | 442 | §14 | — |
| `tests/OpdSimulator.Core.Tests/EventTests.cs` | 49 | §14 | — |
| `tests/OpdSimulator.Core.Tests/EventTraceTests.cs` | 65 | §14 | — |
| `tests/OpdSimulator.Core.Tests/ExponentialSamplerTests.cs` | 42 | §14 | — |
| `tests/OpdSimulator.Core.Tests/FELTests.cs` | 61 | §14 | — |
| `tests/OpdSimulator.Core.Tests/GeneratedSamplesTests.cs` | 96 | §14 | — |
| `tests/OpdSimulator.Core.Tests/GlobalUsings.cs` | 0 | §14 | 3 |
| `tests/OpdSimulator.Core.Tests/NetworkTopologyTests.cs` | 176 | §14 | — |
| `tests/OpdSimulator.Core.Tests/PatientTests.cs` | 46 | §14 | — |
| `tests/OpdSimulator.Core.Tests/Phase8T2SessionMetricsTests.cs` | 244 | §14 | — |
| `tests/OpdSimulator.Core.Tests/Phase8TTests.cs` | 330 | §14 | — |
| `tests/OpdSimulator.Core.Tests/QueueTests.cs` | 61 | §14 | — |
| `tests/OpdSimulator.Core.Tests/SeededRandomSourceTests.cs` | 56 | §14 | — |
| `tests/OpdSimulator.Core.Tests/ServerTests.cs` | 67 | §14 | — |
| `tests/OpdSimulator.Core.Tests/StabilityTests.cs` | 60 | §14 | — |
| `tests/OpdSimulator.Core.Tests/StageFamilyDispatchTests.cs` | 233 | §14 | — |
| `tests/OpdSimulator.Core.Tests/TraceRegressionTests.cs` | 237 | §14 | — |
| `tests/OpdSimulator.Data.Tests/ChiSquareTests.cs` | 63 | §14 | — |
| `tests/OpdSimulator.Data.Tests/DataValidatorTests.cs` | 349 | §14 | — |
| `tests/OpdSimulator.Data.Tests/FittingTests.cs` | 248 | §14 | — |
| `tests/OpdSimulator.Data.Tests/FittingTimeUnitTests.cs` | 74 | §14 | — |
| `tests/OpdSimulator.Data.Tests/FixtureTests.cs` | 68 | §14 | — |
| `tests/OpdSimulator.Data.Tests/GammaFitterTests.cs` | 168 | §14 | — |
| `tests/OpdSimulator.Data.Tests/GeneralDistributionFitterTests.cs` | 225 | §14 | — |
| `tests/OpdSimulator.Data.Tests/GlobalUsings.cs` | 0 | §14 | — |
| `tests/OpdSimulator.Data.Tests/LoaderTests.cs` | 147 | §14 | — |
| `tests/OpdSimulator.Data.Tests/LognormalFitterTests.cs` | 99 | §14 | — |
| `tests/OpdSimulator.Data.Tests/ModeValidatorTests.cs` | 45 | §14 | — |
| `tests/OpdSimulator.Data.Tests/PreprocessTests.cs` | 222 | §14 | — |
| `tests/OpdSimulator.Data.Tests/SessionDateTests.cs` | 307 | §14 | — |
| `tests/OpdSimulator.Data.Tests/TimeParserTests.cs` | 54 | §14 | — |

## Depth caveats

1. **§6 depth is declaration-level for every file, method-level for the
   engine and the coordinator.** `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs` (3,570 lines) is
   documented by its public surface, its gate methods (`ResolveMu`,
   `EffectiveMu`, `TryBuildRunParameters`) and the flows it drives; its private
   property-changed callbacks are not enumerated one by one. The same applies
   to `src/OpdSimulator.App/ViewModels/StageRow.cs` (990) and `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs` (1,326).
2. **§5 was not produced by running the app.** The journey is reconstructed
   from XAML, command bindings and view-model methods. A screenshot would
   confirm the rendering; none was taken.
3. **§14 describes tests by name and harness, not by assertion body.** Assertion
   bodies were sampled, not quoted line by line.
4. **§13 is a register of enforced decisions, not of intent.** 90 `D-`
   identifiers appear in `src/`; 68 are expanded in §13.1–§13.11 and the
   other 22 are named in §13.12 without a claimed rationale. Every row states
   what the cited code does rather than why it was chosen.
