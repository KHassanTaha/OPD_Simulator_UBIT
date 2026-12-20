using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using Serilog;

namespace OpdSimulator.App.ViewModels;

/// <summary>
/// Window-level view model: owns the config, results and Input-tab panels and
/// bridges the user's Start click to a background simulation run (Phase 5). It
/// also routes the Input tab's intent events (upload, clear, use-for-run,
/// stage-sync) to the one data path and the config panel (Phase 7D, RULING 3).
/// The engine runs on a worker thread; every UI update is marshalled back
/// through <see cref="Dispatcher.UIThread"/>. Refusals and errors surface as
/// clean banners on the results panel — never as exceptions in the UI.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    /// <summary>Configuration panel state (Simulation tab, left column).</summary>
    public ConfigPanelViewModel Config { get; }

    /// <summary>Results panel state (Simulation tab, right column). Persisted widget visibility is restored (FR-UI-14).</summary>
    public ResultsPanelViewModel Results { get; } = new(WidgetPreferences.Load());

    /// <summary>Input Analysis state (P1 input charts, Phase 6C) — shared with the Input tab (Phase 7D).</summary>
    public InputAnalysisViewModel InputAnalysis { get; } = new();

    /// <summary>In-program guide state (FR-UI-18), rendered from the embedded user manual.</summary>
    public GuideViewModel Guide { get; } = GuideViewModel.FromEmbedded();

    /// <summary>Merged Input tab state (upload + preview + fit analysis, Phase 7D).</summary>
    public InputTabViewModel InputTab { get; }

    /// <summary>
    /// Single-server textbook answer key (Theory tab, Phase 9Q, FR-UI-44). It
    /// shares no state with the run configuration: a textbook question must not
    /// inherit a λ or μ the user typed for the clinic simulation.
    /// </summary>
    public TheoryTabViewModel TheoryTab { get; } = new();

    /// <summary>
    /// Output-side chi-square verification of the last run's generated samples
    /// (Phase 8B). Owned here and shared with <see cref="ResultsPanelViewModel"/>
    /// so the Results widget binds it under the panel's DataContext; populated
    /// when a run completes, cleared on Clear All and on a refused run.
    /// </summary>
    public SimulationVerificationViewModel SimulationVerification { get; } = new();

    /// <summary>
    /// Analytical validation of the last run against the closed-form M/M/c
    /// metrics (Phase 8C). Owned here and shared with
    /// <see cref="ResultsPanelViewModel"/> so the Results widget binds it under
    /// the panel's DataContext; populated when a comparable run completes,
    /// cleared on Clear All and on a refused run.
    /// </summary>
    public AnalyticalValidationViewModel AnalyticalValidation { get; } = new();

    /// <summary>Raised when the view model asks the shell to select a tab index (RULING 2, Phase 7D).</summary>
    public event EventHandler<int>? TabSelectionChanged;

    /// <summary>
    /// Toasts currently shown over the shell. Used for the post-Clear-All Undo
    /// affordance (FR-UI-13); a toast lives until dismissed or until its action
    /// runs, so the user can take their time before deciding.
    /// </summary>
    public ObservableCollection<ToastItem> Toasts { get; } = new();

    /// <summary>Snapshot taken immediately before the last Clear All, or null when there is nothing to undo.</summary>
    private ConfigUndoState? _lastConfigUndo;

    /// <summary>Results-panel snapshot taken immediately before the last Clear All, or null when no run had completed.</summary>
    private ResultsPanelViewModel.ResultsUndoState? _lastResultsUndo;

    /// <summary>
    /// True while an Undo is replaying the snapshot. The restored binding must
    /// reach the Input tab, but it must not start a fresh auto-fit pass: the
    /// snapshot already carries the fit state that pass would recompute.
    /// </summary>
    private bool _isRestoringUndo;

    /// <summary>
    /// Which arrival-rate estimate the run should use: MLE or window (D-173,
    /// ruling 7).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Owned HERE, at the top, because the control that sets it is on the Input
    /// tab and the value it feeds is built on the Simulation tab. Holding it in
    /// either panel would mean one of them keeps a copy, and two copies of a
    /// parameter is how a run ends up using a λ the user did not pick.
    /// </para>
    /// <para>
    /// Defaults to MLE. Window λ is the better estimator for the window a run
    /// simulates over, but MLE is what the course teaches and what every
    /// pre-existing result was produced with, so changing the default silently
    /// would have moved every historical number.
    /// </para>
    /// </remarks>
    [ObservableProperty]
    private LambdaSource selectedLambdaSource = LambdaSource.Mle;

    /// <summary>
    /// Pushes the choice down to the Input tab's radios whenever the shell
    /// changes it from anywhere other than the radios themselves (D-173).
    /// </summary>
    /// <remarks>
    /// A preset load, a config reset or a test can all set the field directly.
    /// Without this the radio buttons would keep rendering the old choice while
    /// the run used the new one — the display and the arithmetic disagreeing,
    /// which is the failure this separation of ownership was built to prevent.
    /// </remarks>
    partial void OnSelectedLambdaSourceChanged(LambdaSource value)
        => InputTab.RefreshLambdaSource();

    /// <summary>
    /// Set by the root view to open the OS file picker. The single load path
    /// (RULING 3, Phase 7D): both Upload buttons route here.
    /// </summary>
    public Func<Task<string?>>? PickDataFileAsync { get; set; }

    /// <summary>
    /// Raised when a config-field "?" icon asks to open the guide at a section
    /// anchor; the root view switches tabs and selects the section (FR-UI-18).
    /// </summary>
    public event EventHandler<string>? HelpRequested;

    /// <summary>Creates the shell with the application's default configuration panel.</summary>
    public MainViewModel()
        : this(new ConfigPanelViewModel())
    {
    }

    /// <summary>
    /// Creates the shell around an existing configuration panel. Tests use a
    /// panel backed by a temporary preset store so they never read or write
    /// the user's real presets.
    /// </summary>
    /// <param name="config">The configuration panel the shell should drive.</param>
    internal MainViewModel(ConfigPanelViewModel config)
    {
        Config = config ?? throw new ArgumentNullException(nameof(config));
        InputTab = new InputTabViewModel(InputAnalysis);

        // Phase 8W: the fitting unit changes what the Input-tab charts fit, so the
        // shell refits when it moves. The tab refreshes its own λ readouts.
        InputTab.FittingUnitChanged += (_, _) =>
        {
            SyncInputAnalysis();
            Config.RefreshFittedUnitLabels();
        };

        // Ruling 7: the choice lives here; both panels read and write it through
        // delegates so no second copy is kept (D-173).
        Config.LambdaSourceAccessor = () => SelectedLambdaSource;
        InputTab.LambdaSourceAccessor = () => SelectedLambdaSource;
        InputTab.LambdaSourceSetter = source => SelectedLambdaSource = source;

        // The Input tab owns the window selection and derives the λ that
        // selection implies; the config panel reads it at build time so the run
        // uses the figure on screen (D-172).
        Config.WindowLambdaAccessor = () => InputTab.SelectedWindowLambda;
        Config.SelectedWindowAccessor = () => InputTab.SelectedWindow;

        // Phase 9P (D-240): there is ONE unit axis. The Simulation panel's Time unit
        // is the only state; the Input tab derives its fitting unit from it through
        // this accessor, so the fit captions and the λ/μ fields cannot disagree.
        InputTab.TimeUnitAccessor = () => Config.TimeUnit;
        Results.TimeUnit = Config.TimeUnit;

        // The verification widget lives in the Results panel, whose DataContext
        // is the ResultsPanelViewModel; share the single instance so its XAML
        // can bind it (Phase 8B).
        Results.SimulationVerification = SimulationVerification;
        Results.AnalyticalValidation = AnalyticalValidation;

        // FR-UI-19: a preset captures the Results panel's visible widgets and
        // restores them on load; the Config panel exposes the accessor so the
        // preset code stays in one place and neither panel keeps a copy.
        Config.VisibleWidgetsAccessor = () => Results.VisibleWidgets;
        Config.ApplyVisibleWidgets = Results.ApplyVisibleWidgets;

        Config.RunRequested += OnRunRequested;
        Config.SimulationInputChanged += (_, _) => Results.ClearRunError();
        AnalyticalValidation.SteadyStateValidationRequested += OnSteadyStateValidationRequested;
        Config.PropertyChanged += OnConfigPropertyChanged;
        Config.DataBindingChanged += OnConfigDataBindingChanged;
        Config.SignificanceLevel.PropertyChanged += OnSignificanceLevelChanged;
        // Phase 8L: a row's family is an input to the Input tab's per-stage
        // chi-square, so a family edit refreshes it.
        Config.StageServiceFamiliesChanged += OnStageServiceFamiliesChanged;

        // One picker, one load path: both the config panel's Upload and the
        // Input tab's Upload converge on PickAndLoadDataFileAsync (RULING 3).
        Config.HelpRequested += (_, anchor) => HelpRequested?.Invoke(this, anchor);
        Config.UploadRequested += OnUploadRequested;
        Config.NavigateToInputTabRequested += OnNavigateToInputTabRequested;
        InputTab.UploadFileRequested += OnUploadRequested;
        InputTab.ClearFileRequested += OnClearFileRequested;
        InputTab.UseForSimulationRequested += OnUseForSimulationRequested;
        InputTab.StageMismatchSyncRequested += OnStageMismatchSyncRequested;
        InputTab.StageMismatchKeepRequested += OnStageMismatchKeepRequested;

        UpdateConfigSourceStatus();
    }

    /// <summary>
    /// Refreshes the Input Analysis charts whenever the config's distribution
    /// choices change (user switches a dropdown), and keeps the data strip and
    /// the Input tab's mismatch warning in sync with the config.
    /// </summary>
    /// <remarks>
    /// Only the inter-arrival dropdown is watched here. The global service dropdown
    /// no longer reaches the run, so watching it would refresh the tab in response to
    /// an edit that changes nothing. Per-stage service families are
    /// watched through <see cref="ConfigPanelViewModel.StageServiceFamiliesChanged"/>
    /// instead, which fires for the edit that actually moves a verdict (8L).
    /// </remarks>
    private void OnConfigPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ConfigPanelViewModel.InterArrivalDistribution))
        {
            SyncInputAnalysis();
        }

        if (e.PropertyName == nameof(ConfigPanelViewModel.SourceMode))
        {
            UpdateConfigSourceStatus();
        }

        // A preset selection replaces the whole configuration, so a refusal
        // banner from the previous one no longer describes what is on screen.
        if (e.PropertyName == nameof(ConfigPanelViewModel.SelectedPresetName))
        {
            Results.ClearRunError();
        }

        // Phase 9P (D-240): the Input tab's fitting unit is derived from this one
        // value, so a unit change must restate its λ readouts and refit its charts
        // through the existing gen guard. This is the only place the unit moves,
        // which is why the old second selector could be deleted outright.
        if (e.PropertyName == nameof(ConfigPanelViewModel.TimeUnit))
        {
            InputTab.RefreshFittingUnit();
            Results.TimeUnit = Config.TimeUnit;
        }

        if (e.PropertyName is nameof(ConfigPanelViewModel.IsStageMismatchWarningVisible)
            or nameof(ConfigPanelViewModel.StageMismatchMessage))
        {
            SyncStageMismatchToInputTab();
        }

        // FR-UI-19: a preset whose data file is missing clears the file and
        // sets the inline reselect message on DataStatus; mirror it onto the
        // Input tab's file status line so the message appears where the file
        // would have been.
        if (e.PropertyName == nameof(ConfigPanelViewModel.DataStatus) && Config.Binding is null)
        {
            InputTab.StatusText = Config.DataStatus;
        }
    }

    /// <summary>
    /// Generation counter for the load-time auto-fit. A second file loaded while
    /// the first is still fitting must not let the older report overwrite it.
    /// </summary>
    private int _autoFitGeneration;

    /// <summary>Refreshes the Input Analysis charts when a data file is loaded or cleared.</summary>
    private void OnConfigDataBindingChanged(object? sender, EventArgs e)
    {
        // A new file (or a cleared one) is a new configuration; the previous
        // run's refusal no longer applies to it.
        Results.ClearRunError();
        SyncInputAnalysis();

        if (Config.Binding is { } binding)
        {
            InputTab.SetLoadedFile(binding);
        }
        else
        {
            InputTab.Clear();
        }

        UpdateConfigSourceStatus();
        SyncStageMismatchToInputTab();
        if (!_isRestoringUndo)
        {
            StartAutoFitPass();
        }
    }

    /// <summary>
    /// Chooses the run's families from the newly loaded file off the UI thread
    /// (Phase 9C, D-231). <see cref="ConfigPanelViewModel.IsAutoFitting"/> is
    /// raised before the pass and cleared by the pass that still owns the
    /// generation; a superseded pass leaves the flag to its successor. 9P's gate
    /// reads it, so a fit that failed must never leave Start blocked forever. One
    /// explicit chart sync after the apply is enough: the panel suppresses the
    /// family notifications raised by its own write.
    /// </summary>
    private void StartAutoFitPass()
    {
        var binding = Config.Binding;
        if (binding is not { IsUsable: true })
        {
            Config.IsAutoFitting = false;
            return;
        }

        int generation = ++_autoFitGeneration;
        double alpha = Config.SignificanceLevelForRun;
        Config.IsAutoFitting = true;

        Task.Run(() =>
        {
            AutoFitReport? report = null;
            try
            {
                report = AutoFitService.Fit(binding, alpha);
            }
            catch (Exception ex)
            {
                // A fit refusal is disclosed by the panel; an unexpected exception
                // is logged with the file named and must not strand the gate.
                Log.Error(ex, "Auto-fit failed for {File}", binding.SourcePath ?? "(in-memory)");
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (generation != _autoFitGeneration)
                {
                    Log.Warning("Auto-fit superseded by a newer load; dropping stale report for {File}",
                        binding.SourcePath ?? "(in-memory)");
                    return;
                }

                try
                {
                    if (report is not null)
                    {
                        Config.ApplyAutoFit(report);
                        SyncInputAnalysis();
                    }
                }
                finally
                {
                    Config.IsAutoFitting = false;
                }
            });
        });
    }

    /// <summary>
    /// The significance level feeds the chi-square verdict captions on the
    /// Input Analysis cards, so an α edit refreshes them too.
    /// </summary>
    private void OnSignificanceLevelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ConfigFieldViewModel.Value))
        {
            SyncInputAnalysis();
        }
    }

    /// <summary>
    /// Re-derives the Input Analysis charts from the current binding and the
    /// distribution choices the run will use. Runs the fit on the background
    /// thread and builds the chart controls on the UI thread (G5).
    /// </summary>
    /// <remarks>
    /// The service families are read per stage from the configured rows, not from
    /// one global value (Phase 8L). That is the same source the coordinator and the
    /// Results Panel use, so the Input tab and the Results Panel cannot disagree
    /// about which family a stage was tested against. Inter-arrival stays a single
    /// global value because arrivals really are one engine-wide stream.
    /// </remarks>
    private void SyncInputAnalysis()
        => InputAnalysis.ApplyAsync(
            Config.Binding,
            Config.InterArrivalDistribution ?? "Exponential",
            Config.StageServiceFamilies,
            Config.SignificanceLevelForRun,
            InputTab.SelectedFittingUnit,
            Config.CurrentDataFitCaptions);

    /// <summary>
    /// A stage's family changed, so the tab's per-stage verdicts are stale.
    /// </summary>
    private void OnStageServiceFamiliesChanged(object? sender, EventArgs e) => SyncInputAnalysis();

    /// <summary>Mirrors the config panel's stage-mismatch state into the Input tab's warning.</summary>
    private void SyncStageMismatchToInputTab()
        => InputTab.ApplyStageMismatch(Config.IsStageMismatchWarningVisible, Config.StageMismatchMessage);

    /// <summary>Derives the Simulation-tab strip's one-line status from the active data path.</summary>
    private void UpdateConfigSourceStatus()
        => Config.ConfigSourceStatus = Config.LoadedFileName is { Length: > 0 } file
            ? $"Using file: {file}"
            : Config.SourceMode == DataSourceMode.EnterManually
                ? "Entering parameters manually"
                : "No data — enter manually or upload in the Input tab.";

    private void OnNavigateToInputTabRequested(object? sender, EventArgs e) => SetSelectedTabIndex(1);

    /// <summary>Asks the shell to select a tab (handled by the root view, RULING 2, Phase 7D).</summary>
    public void SetSelectedTabIndex(int index) => TabSelectionChanged?.Invoke(this, index);

    private void OnUseForSimulationRequested(object? sender, EventArgs e)
    {
        Config.SourceMode = DataSourceMode.FitFromData;

        // Phase 8Q.1 (rulings 6): the recorded HISTORICAL server counts seed the
        // Stages section once, on this explicit click. They are acknowledged
        // straight after so a later visit to this tab — with no edit in between —
        // cannot overwrite a configuration the user has since tuned by hand.
        if (InputTab.SeedableServerCounts is { Count: > 0 } counts)
        {
            Config.SeedServerCountsFromHistory(counts);
            InputTab.AcknowledgeSeededServerCounts();
        }

        SetSelectedTabIndex(0);
    }

    private void OnStageMismatchSyncRequested(object? sender, EventArgs e) => Config.SyncStagesToData();

    private void OnStageMismatchKeepRequested(object? sender, EventArgs e) => Config.DismissStageMismatchWarning();

    private void OnClearFileRequested(object? sender, EventArgs e) => Config.ClearLoadedFile();

    private async void OnUploadRequested(object? sender, EventArgs e) => await PickAndLoadDataFileAsync();

    /// <summary>
    /// The one data-file load path (RULING 3, Phase 7D): both Upload buttons
    /// reach here, the shell's picker resolves a path, and the file is applied
    /// once to the config panel — which then pushes the binding to every
    /// subscriber through <see cref="ConfigPanelViewModel.DataBindingChanged"/>.
    /// </summary>
    public async Task PickAndLoadDataFileAsync()
    {
        if (PickDataFileAsync is null)
        {
            return;
        }

        try
        {
            string? path = await PickDataFileAsync();
            if (!string.IsNullOrWhiteSpace(path))
            {
                Config.ApplyLoadedFile(path);
            }
        }
        catch (Exception ex)
        {
            // AGENTS §12.4: never swallow; the picker is the only failure point.
            Log.Error(ex, "Data-file picker failed");
        }
    }

    /// <summary>
    /// Full reset to the fresh-launch state (Phase 5c.4): clears every config
    /// field, which also unloads the uploaded data file and drops its fitted
    /// parameters, and returns the results panel to the welcome card (empty
    /// widgets, no banner). Invoked by the ConfigPanel view after the user
    /// confirms the "Clear All" themed dialog.
    /// </summary>
    public void ResetAll()
    {
        // Capture first: these two snapshots are exactly what the Undo toast
        // promises to put back (FR-UI-13).
        _lastConfigUndo = Config.CaptureUndoState();
        _lastResultsUndo = Results.CaptureUndoState();

        Config.ResetToDefaults();
        Results.Reset();
        SimulationVerification.Clear();
        AnalyticalValidation.Clear();

        // Only the latest Clear All is undoable; replacing the toast prevents a
        // stale Undo from restoring a state the user has already moved past.
        Toasts.Clear();
        Toasts.Add(ToastItem.WithAction(
            "Configuration, uploaded file and results cleared.",
            "Undo",
            UndoClearAllCommand));

        Log.Information("Clear All requested: config, uploaded data and results reset to the launch state");
    }

    /// <summary>
    /// Replays the state captured by the most recent <see cref="ResetAll"/>
    /// (FR-UI-13). The action is one-shot: the snapshot is consumed before it is
    /// replayed, so a second click cannot restore a state twice.
    /// </summary>
    [RelayCommand]
    private void UndoClearAll()
    {
        if (_lastConfigUndo is not { } configUndo)
        {
            return;
        }

        var resultsUndo = _lastResultsUndo;
        _lastConfigUndo = null;
        _lastResultsUndo = null;
        Toasts.Clear();

        _isRestoringUndo = true;
        try
        {
            Config.RestoreUndoState(configUndo);
        }
        finally
        {
            _isRestoringUndo = false;
        }

        if (resultsUndo is null)
        {
            return;
        }

        Results.RestoreUndoState(resultsUndo);

        // The two verification widgets are owned here, not by the results panel,
        // so they are rebuilt from the same outcome the panel just replayed.
        if (resultsUndo.Outcome.Result is not null && resultsUndo.Parameters is not null)
        {
            ApplyVerification(resultsUndo.Outcome, resultsUndo.Parameters);
            ApplyAnalyticalValidation(resultsUndo.Outcome, resultsUndo.Parameters);
        }
        else
        {
            SimulationVerification.Clear();
            AnalyticalValidation.Clear();
        }

        Log.Information("Clear All undone: configuration, uploaded data and results restored");
    }

    /// <summary>Dismisses one toast from the shell's toast host.</summary>
    /// <param name="toast">The toast the user closed, or null when none was supplied.</param>
    [RelayCommand]
    private void DismissToast(ToastItem? toast)
    {
        if (toast is not null)
        {
            Toasts.Remove(toast);
        }
    }

    /// <summary>
    /// One line describing where this run's parameters came from, for the
    /// calculations dialog (Phase 8M, D-164). The two paths of AGENTS §19 read
    /// very differently to someone auditing the maths, so the dialog says which
    /// one produced the numbers rather than leaving it to be guessed.
    /// </summary>
    private string DescribeParameterSource()
    {
        var file = Config.LoadedFileName;
        var filePart = string.IsNullOrWhiteSpace(file)
            ? "no data file loaded"
            : $"fitted from {file}";
        return Config.SourceMode == DataSourceMode.EnterManually
            ? "entered manually (with fitted values shown where a field was left blank)"
            : filePart;
    }

    private void OnRunRequested(object? sender, EventArgs e)
    {
        if (Config.TryBuildRunParameters() is not { } parameters)
        {
            // Defence in depth: Start is gated on the config, so this should be
            // unreachable; still surface a clean banner rather than crash.
            Results.StartRun();
            Results.CompleteRun(new RunOutcome(null, Array.Empty<Models.FitReport>(),
                Array.Empty<string>(), SimulationCoordinator.DefaultExitProbability, 0.0,
                "The run could not be built from the current configuration. Check the fields marked in red."));
            return;
        }

        Results.StartRun();
        Results.SetChiSquareAlpha(Config.SignificanceLevelForRun);

        Task.Run(() =>
        {
            RunOutcome outcome;
            try
            {
                outcome = SimulationCoordinator.Run(parameters, Config.Binding,
                    status => Dispatcher.UIThread.Post(() => Results.StatusText = status),
                    Config.SignificanceLevelForRun);
            }
            catch (Exception ex)
            {
                // The coordinator already converts known refusals into an
                // outcome; anything that fell through is a defect — log it and
                // still refuse cleanly (AGENTS §12.4: never swallow).
                Log.Error(ex, "Unexpected simulator failure");
                outcome = new RunOutcome(null, Array.Empty<Models.FitReport>(),
                    Array.Empty<string>(), SimulationCoordinator.DefaultExitProbability, 0.0,
                    "The simulator stopped unexpectedly. See logs/errors-*.log for details.");
            }

            Dispatcher.UIThread.Post(() =>
            {
                Results.CompleteRun(outcome, parameters, DescribeParameterSource(), Config.Binding);
                ApplyVerification(outcome, parameters);
                ApplyAnalyticalValidation(outcome, parameters);
            });
        });
    }

    /// <summary>
    /// Populates the output-side verification widget from the finished run
    /// (Phase 8B, updated by 8K). Each stage is verified against its own
    /// configured service spec. A refused/crashed run clears the widget.
    /// </summary>
    /// <param name="outcome">The completed run outcome.</param>
    /// <param name="parameters">The parameters the run used (supplies the configured families).</param>
    private void ApplyVerification(RunOutcome outcome, SimulationParameters parameters)
    {
        if (outcome.Result is null)
        {
            SimulationVerification.Clear();
            return;
        }

        // Per-stage specs, not one family repeated: 8K lets each stage differ, and the
        // verifier must test each stage against the distribution that stage actually
        // used. The old Repeat(shim) path made a Normal stage verify as if it were the
        // first stage's family.
        SimulationVerification.ApplyAsync(
            outcome.Result,
            parameters.InterArrivalDistribution,
            parameters.ServiceFamilies,
            Config.SignificanceLevelForRun);
    }

    /// <summary>
    /// Populates the analytical-validation widget from the finished run
    /// (Phase 8C). The per-stage λ, μ and c are read back from the run's own
    /// <see cref="StageMetrics"/> so the comparison is apples-to-apples with the
    /// simulated numbers (including the exit-probability-adjusted downstream
    /// arrival rates). A refused/crashed run clears the widget; a run that fails
    /// the M/M/c assumptions yields an empty table plus the explanatory message.
    /// </summary>
    /// <param name="outcome">The completed run outcome.</param>
    /// <param name="parameters">The parameters the run used (supplies the configured families).</param>
    private void ApplyAnalyticalValidation(RunOutcome outcome, SimulationParameters parameters)
    {
        if (outcome.Result is null)
        {
            AnalyticalValidation.Clear();
            return;
        }

        // The service refuses the models whose assumptions the run violates and
        // names the reason. It is handed BOTH the family names and the specs: the
        // specs are authoritative for Cs² and for the family the engine actually
        // sampled, and the names keep a spec-less caller (the CLI) working. The
        // arrival spec carries Ca²; passing the name alone was what forced Ca² = 1
        // for every run before D-211.
        var serviceFamilies = parameters.ServiceFamilies
            .Select(spec => spec.Family.ToString())
            .ToList();
        var stageInputs = outcome.Result.StageMetrics
            .Select(m => (m.ArrivalRate, m.ServiceRate, m.ServerCount))
            .ToList();
        AnalyticalValidation.ApplyAsync(
            outcome.Result,
            parameters.InterArrivalDistribution,
            serviceFamilies,
            stageInputs,
            parameters.ServiceFamilies,
            parameters.ArrivalDistribution);
    }

    /// <summary>
    /// Runs the widget's dedicated steady-state validation (D-137).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The run is a COPY of the current parameters with the mode forced to
    /// DiagnosticTrace and the horizon to the steady-state threshold. That keeps
    /// the clinic-day results the user asked for on screen while still giving the
    /// closed forms a run long enough to be compared — the alternative, refusing
    /// forever on a 165-minute session, is what made the widget unusable in the
    /// demo (B-014).
    /// </para>
    /// <para>
    /// The copy keeps the same seed and every distribution, so the comparison
    /// describes the configuration on screen, not a different model.
    /// </para>
    /// </remarks>
    private async Task RunSteadyStateValidationAsync()
    {
        if (Config.TryBuildRunParameters() is not { } parameters)
        {
            return;
        }

        var validationParameters = parameters with
        {
            RunMode = RunMode.DiagnosticTrace,
            HorizonMinutes = AnalyticalValidationService.MinimumSteadyStateMinutes,
            GeneratorDays = 1,
            DailyCap = null,
        };

        AnalyticalValidation.IsSteadyStateRunning = true;
        try
        {
            RunOutcome outcome = await Task.Run(() => SimulationCoordinator.Run(
                validationParameters,
                Config.Binding,
                _ => { },
                Config.SignificanceLevelForRun));

            ApplyAnalyticalValidation(outcome, validationParameters);
        }
        finally
        {
            AnalyticalValidation.IsSteadyStateRunning = false;
        }
    }

    /// <summary>
    /// Event-handler wrapper for <see cref="RunSteadyStateValidationAsync"/>.
    /// </summary>
    /// <remarks>
    /// An <c>async void</c> handler is the one place the pattern is correct: the
    /// framework gives an event no task to await. The try/catch is the price —
    /// without it an exception from the background run would reach the unhandled
    /// exception handler and crash the app (AGENTS §12.3).
    /// </remarks>
    private async void OnSteadyStateValidationRequested(object? sender, EventArgs e)
    {
        try
        {
            await RunSteadyStateValidationAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Steady-state validation run failed");
            AnalyticalValidation.IsSteadyStateRunning = false;
            AnalyticalValidation.ApplyRows(
                Array.Empty<ComparisonRow>(),
                "The steady-state validation run failed unexpectedly. See logs/errors-*.log for details.");
        }
    }
}
