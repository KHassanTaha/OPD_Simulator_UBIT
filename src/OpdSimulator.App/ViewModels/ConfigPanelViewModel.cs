using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Stages;
using OpdSimulator.Core.Queues;
using OpdSimulator.Data.Fitting;
using OpdSimulator.Data.Parameters;
using Serilog;

namespace OpdSimulator.App.ViewModels;

/// <summary>
/// Drives the configuration panel (Phase 4): data upload state, distribution
/// and parameter-mode choices, per-stage parameters, horizon and advanced
/// options, plus the pinned Start / Clear-All actions. Validation is
/// blur-based and deterministic (AGENTS §16.9); the p_exit boundary [0,1)
/// mirrors the Core contract exactly. No Core engine call yet — Phase 5 wires
/// the run.
/// </summary>
public partial class ConfigPanelViewModel : ObservableObject
{
    /// <summary>Current configured nodes and effective routing preview.</summary>
    [ObservableProperty]
    private ClinicNetworkPreview _networkPreview = new(Array.Empty<ClinicNetworkNode>(), "Configure stages to preview routing.");

    /// <summary>Enables priority assignment and configured queue disciplines.</summary>
    [ObservableProperty]
    private bool _priorityEnabled;

    /// <summary>Comma-separated relative probabilities, highest class first.</summary>
    [ObservableProperty]
    private string _priorityWeights = "0.2,0.3,0.5";

    /// <summary>Use priority frequencies from the loaded data.</summary>
    [ObservableProperty]
    private bool _importPriorityWeights;

    partial void OnPriorityEnabledChanged(bool value)
    {
        foreach (var row in StageRows)
            row.ShowPriorityDiscipline = value;
        RecomputeBlockingState();
    }
    partial void OnPriorityWeightsChanged(string value) => RecomputeBlockingState();
    partial void OnImportPriorityWeightsChanged(bool value) => RecomputeBlockingState();

    private double[]? ParsePriorityWeights()
    {
        var values = PriorityWeights.Split(',').Select(part =>
            double.TryParse(part.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : double.NaN).ToArray();
        return values.Length is >= 1 and <= 10 && values.All(n => double.IsFinite(n) && n >= 0)
            && values.Sum() > 0 && double.IsFinite(values.Sum()) ? values : null;
    }

    /// <summary>Default stage names used to seed fresh rows (spec §4).</summary>
    private static readonly string[] DefaultStageNames = { "Reception", "Screening", "Doctor" };

    // Section names as the panel heads them, used only by the Start gate's
    // fallback reason so it can point at the section that still needs attention
    // (Phase 9P, D-244).
    private const string ModelSection = "the \"2 · Model\" section";
    private const string ParametersSection = "the \"3 · Parameters\" section";
    private const string StagesSection = "the \"4 · Stages\" section";
    private const string HorizonSection = "the \"5 · Horizon\" section";
    private const string AdvancedSection = "the \"6 · Advanced\" section";

    /// <summary>Distribution options offered by both model dropdowns.</summary>
    /// <remarks>
    /// "Poisson" is the historical label for the exponential inter-arrival
    /// process and maps to <see cref="DistributionFamily.Exponential"/>; it is
    /// kept so existing presets still load. Every other entry names an enum
    /// member. Phase 8V added the families that were missing from this list but
    /// already supported by the fitter and the service-stage dropdown, so the
    /// arrival process can be configured as a genuine G (Gamma, Lognormal, ...)
    /// rather than only as a Poisson process.
    /// </remarks>
    public IReadOnlyList<string> Distributions { get; } =
        new[] { "Exponential", "Poisson", "Deterministic", "Normal", "Lognormal", "Gamma", "Uniform" };

    /// <summary>
    /// The six families offered by the per-stage and default-family dropdowns
    /// (Phase 8K, D-150). Enum-typed so the row and the defaults cannot drift apart
    /// the way two string lists can.
    /// </summary>
    public IReadOnlyList<DistributionFamily> StageFamilyOptions { get; } =
        Enum.GetValues<DistributionFamily>();

    /// <summary>
    /// Service family stamped onto every NEW stage row (Phase 8K, D-150, task 8K.4).
    /// </summary>
    /// <remarks>
    /// A default for creation, not a run-wide override: changing it leaves existing rows
    /// alone, by design. A user who tuned one stage to Normal did not ask for the other
    /// two to change when they later edited a default, so propagation is the explicit
    /// "Apply to all stages" button and nothing else.
    /// </remarks>
    [ObservableProperty]
    private DistributionFamily _defaultStageServiceFamily = DistributionFamily.Exponential;

    /// <summary>
    /// Arrival family stamped onto every NEW stage row, and shown on the row as the
    /// family's own record of intent (Phase 8K, D-150, task 8K.4).
    /// </summary>
    /// <remarks>
    /// Separate from the Model section's inter-arrival dropdown, which stays the value
    /// the run actually uses: arrivals are generated engine-wide and Core has no
    /// per-stage arrival family. This is the row's label for that one process.
    /// </remarks>
    [ObservableProperty]
    private DistributionFamily _defaultStageArrivalFamily = DistributionFamily.Exponential;

    /// <summary>Day-of-week options for a multi-day run (clinic week, CONTEXT §1.1).</summary>
    public IReadOnlyList<string> StartDays { get; } =
        new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Saturday" };

    /// <summary>Trace detail levels offered by the advanced dropdown.</summary>
    public IReadOnlyList<string> TraceLevels { get; } =
        new[] { "Minimal", "Standard", "Detailed", "Debug" };

    public ConfigPanelViewModel()
        : this(presetStore: null)
    {
    }

    /// <summary>
    /// Creates the panel with an explicit preset store (tests use a temp
    /// directory so they never read or write the user's real presets).
    /// </summary>
    /// <param name="presetStore">Store to use, or null for the default ApplicationData store.</param>
    public ConfigPanelViewModel(PresetStore? presetStore)
    {
        PresetStore = presetStore ?? new PresetStore();
        StageCount.Value = DefaultStages.ToString();
        foreach (var field in new[] { DailyCap, ManualLambda, ManualMuPerStage, PExit, PBypass,
                     StageCount, SignificanceLevel, Days, Seed, ArrivalSpread, CustomMinutes })
        {
            field.ValueChanged += (_, _) => RunInputChanged?.Invoke();
        }

        SignificanceLevel.ValueChanged += (_, _) => OnSimulationInputChanged();
        ManualLambda.ValueChanged += (_, _) =>
        {
            RecomputeRho();
            OnSimulationInputChanged();
        };
        ManualMuPerStage.ValueChanged += (_, _) =>
        {
            // A comma-list edit changes each stage's effective μ source.
            RecomputeRho();
            RefreshStageSourceLabels();
            OnSimulationInputChanged();
        };
        // The ρ preview is the run's topology, so it depends on the routing
        // probabilities as much as on λ and μ.
        PExit.ValueChanged += (_, _) =>
        {
            if (!_isRoutingAutoFill)
            {
                _pExitProvenance = FieldProvenance.UserSet;
            }
            RecomputeRoutingWarnings();
            RecomputeRho();
            OnSimulationInputChanged();
        };
        PBypass.ValueChanged += (_, _) =>
        {
            if (!_isRoutingAutoFill)
            {
                _pBypassProvenance = FieldProvenance.UserSet;
            }
            RecomputeRoutingWarnings();
            RecomputeRho();
            OnSimulationInputChanged();
        };
        StageCount.ValueChanged += (_, _) => OnStageCountEdited();
        StageRows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(StagesSectionSummary));
        SignificanceLevel.ValueChanged += (_, _) => OnPropertyChanged(nameof(ModelSectionSummary));
        Days.ValueChanged += (_, _) => OnPropertyChanged(nameof(HorizonSectionSummary));
        Seed.ValueChanged += (_, _) => OnPropertyChanged(nameof(AdvancedSectionSummary));
        // The arrival spread participates in the Start gate, so an edit must
        // re-evaluate it immediately — the same reason λ and the comma-list μ do.
        ArrivalSpread.ValueChanged += (_, _) => OnSimulationInputChanged();
        Days.ValueChanged += (_, _) => OnSimulationInputChanged();
        DailyCap.ValueChanged += (_, _) =>
        {
            RecomputeRho();
            OnSimulationInputChanged();
        };
        CustomMinutes.ValueChanged += (_, _) => OnSimulationInputChanged();
        Seed.ValueChanged += (_, _) => OnSimulationInputChanged();
        EnsureStageCount(DefaultStages);
        // The effective-value sentence exists from launch, not only after the
        // first file — a fresh user still deserves to know the default.
        RecomputeRoutingWarnings();
        RefreshPresetNames();
    }

    private const int DefaultStages = 3;

    /// <summary>Upload button: raises <see cref="UploadRequested"/> (the view resolves the file path).</summary>
    public event EventHandler? UploadRequested;

    /// <summary>Clear-All button: raises <see cref="ClearAllRequested"/> (the view confirms via ThemedDialog first).</summary>
    public event EventHandler? ClearAllRequested;

    /// <summary>
    /// Raised when the user clicks Start Calculation. The parent view model
    /// subscribes, snaps the parameters into a <see cref="SimulationParameters"/>
    /// and runs them on a background thread (Phase 5).
    /// </summary>
    public event EventHandler? RunRequested;

    /// <summary>Hosts the run: raises <see cref="RunRequested"/> (validation is blur-based on the config fields).</summary>
    [RelayCommand(CanExecute = nameof(CanStartCalculation))]
    private void StartCalculation() => RunRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Uploads the patient data file (the view resolves the picker path).</summary>
    [RelayCommand]
    private void UploadData() => UploadRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Asks the view to confirm a full reset before clearing any field.</summary>
    [RelayCommand]
    private void ClearAll() => ClearAllRequested?.Invoke(this, EventArgs.Empty);


    /// <summary>Label for the "fit the parameters from an uploaded data file" path.</summary>
    public const string FitFromDataLabel = "Fit from an uploaded data file";

    /// <summary>Label for the "enter the parameters manually" path.</summary>
    public const string EnterManuallyLabel = "Enter parameters manually";

    /// <summary>The two data-source labels offered by the mode selector, in dropdown order.</summary>
    public IReadOnlyList<string> SourceModeOptions { get; } =
        new[] { FitFromDataLabel, EnterManuallyLabel };

    /// <summary>
    /// Which parameter source drives a run (default <see cref="DataSourceMode.FitFromData"/>).
    /// The enum is the single source of truth; the string-backed dropdown is kept
    /// in sync through <see cref="SourceModeSelection"/> (Phase 7C).
    /// </summary>
    [ObservableProperty]
    private DataSourceMode sourceMode = DataSourceMode.FitFromData;

    /// <summary>The dropdown's committed label, kept in sync with <see cref="SourceMode"/> (string-based DropdownField seam).</summary>
    [ObservableProperty]
    private string sourceModeSelection = FitFromDataLabel;

    /// <summary>
    /// Whether the data-source status strip is shown — only while fitting from
    /// data (7C.3, G1). In manual mode there is no file to manage, so the strip
    /// is hidden rather than dimmed (D-225/R1).
    /// </summary>
    public bool IsDataSourceStripVisible => SourceMode == DataSourceMode.FitFromData;

    /// <summary>Whether the comma-list μ field is shown — only while fitting from data (7C.5).</summary>
    public bool IsCommaListMuVisible => SourceMode == DataSourceMode.FitFromData;

    partial void OnSourceModeSelectionChanged(string value)
    {
        var mode = string.Equals(value, EnterManuallyLabel, StringComparison.Ordinal)
            ? DataSourceMode.EnterManually
            : DataSourceMode.FitFromData;
        if (mode != SourceMode)
        {
            SourceMode = mode;
        }
    }

    partial void OnSourceModeChanged(DataSourceMode value)
    {
        OnPropertyChanged(nameof(ParametersSectionSummary));
        // Keep the string-backed dropdown seam in sync when the mode is set
        // programmatically (ResetToDefaults, tests) as well as from the UI.
        string label = value == DataSourceMode.EnterManually ? EnterManuallyLabel : FitFromDataLabel;
        if (!string.Equals(SourceModeSelection, label, StringComparison.Ordinal))
        {
            SourceModeSelection = label;
        }

        if (value == DataSourceMode.EnterManually && string.IsNullOrWhiteSpace(PExit.Value))
        {
            // A manual run has no fitted p_exit to fall back on, so seed the
            // documented default (7C.5). Switching back never clears it.
            PExit.Value = "0.4";
        }

        if (value == DataSourceMode.EnterManually && !ParametersIsOptionalEnabled)
        {
            // The λ / μ / p_exit fields live in the optional Parameters section;
            // manual mode requires them, so turn the section on (7C.5).
            ParametersIsOptionalEnabled = true;
        }

        OnPropertyChanged(nameof(IsDataSourceStripVisible));
        OnPropertyChanged(nameof(IsCommaListMuVisible));
        RefreshStageSourceLabels();
        RecomputeRho();
        OnSimulationInputChanged();
    }


    /// <summary>Status line under the Upload button ("No file loaded" or "Loaded N rows from …").</summary>
    [ObservableProperty]
    private string _dataStatus = "No file loaded";

    /// <summary>Name of the last successfully loaded file, or null.</summary>
    public string? LoadedFileName { get; private set; }

    /// <summary>
    /// Full path of the last successfully loaded data file, or null. Presets
    /// store this so a saved configuration can re-open its data (FR-UI-19);
    /// <see cref="LoadedFileName"/> stays the display name.
    /// </summary>
    public string? LoadedFilePath { get; private set; }


    /// <summary>Selected inter-arrival distribution (label; value maps in the VM).</summary>
    [ObservableProperty]
    private string? _interArrivalDistribution = "Exponential";

    /// <summary>
    /// Spread parameter for the configured arrival family (Phase 8V, D-211).
    /// </summary>
    /// <remarks>
    /// The arrival MEAN is fixed by λ and is never typed twice; this field carries
    /// only the shape. Its meaning follows the family, which is why the label and
    /// the watermark are bound rather than hard-coded: Gamma takes shape k
    /// (<c>Ca² = 1/k</c>), Normal and Lognormal take a standard deviation in
    /// minutes, and Uniform takes a half-width in minutes. Exponential and
    /// Deterministic have no free spread parameter, so the field is hidden.
    /// </remarks>
    public ConfigFieldViewModel ArrivalSpread { get; } = new();

    /// <summary>The family the arrival dropdown currently names.</summary>
    public DistributionFamily ArrivalFamily => ParseArrivalFamily(InterArrivalDistribution);

    /// <summary>True when the selected arrival family has a spread parameter to enter.</summary>
    public bool ArrivalSpreadVisible =>
        ArrivalFamily is DistributionFamily.Gamma
            or DistributionFamily.Normal
            or DistributionFamily.Lognormal
            or DistributionFamily.Uniform;

    /// <summary>Label for <see cref="ArrivalSpread"/>, naming the units the family expects.</summary>
    public string ArrivalSpreadLabel => ArrivalFamily switch
    {
        DistributionFamily.Gamma => "Arrival shape k (Ca² = 1/k)",
        DistributionFamily.Normal => "Arrival std dev (minutes)",
        DistributionFamily.Lognormal => "Arrival std dev (minutes)",
        DistributionFamily.Uniform => "Arrival half-width (minutes)",
        _ => "Arrival spread"
    };

    /// <summary>Format-demonstrating placeholder for <see cref="ArrivalSpread"/>.</summary>
    public string ArrivalSpreadWatermark => ArrivalFamily switch
    {
        DistributionFamily.Gamma => "e.g., 4",
        DistributionFamily.Normal => "e.g., 1.5",
        DistributionFamily.Lognormal => "e.g., 3",
        DistributionFamily.Uniform => "e.g., 1",
        _ => ""
    };

    /// <summary>Tooltip for <see cref="ArrivalSpread"/>, explaining what the number does.</summary>
    public string ArrivalSpreadTooltip => ArrivalFamily switch
    {
        DistributionFamily.Gamma =>
            "Gamma shape k. The arrival rate λ fixes the mean; k fixes the shape. Ca² = 1/k, so k = 4 gives Ca² = 0.25.",
        DistributionFamily.Normal =>
            "Standard deviation of the inter-arrival time in minutes. Draws at or below zero are redrawn, truncating the distribution at zero.",
        DistributionFamily.Lognormal =>
            "Standard deviation of the inter-arrival time in minutes (the lognormal is parameterised by the mean and standard deviation of X).",
        DistributionFamily.Uniform =>
            "Half-width in minutes. The distribution runs from (mean − half-width) to (mean + half-width) and must keep the lower bound above zero.",
        _ => "This family has no spread parameter."
    };

    /// <summary>Maps a dropdown label to a family, treating the legacy "Poisson" label as Exponential.</summary>
    /// <param name="name">The label shown in the arrival dropdown, or null.</param>
    /// <returns>The matching family; Exponential for a blank or unrecognised label.</returns>
    public static DistributionFamily ParseArrivalFamily(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name == "Poisson")
        {
            return DistributionFamily.Exponential;
        }

        return Enum.TryParse<DistributionFamily>(name, ignoreCase: true, out var family)
            ? family
            : DistributionFamily.Exponential;
    }

    /// <summary>
    /// Re-announces the arrival-spread label, watermark and tooltip when the family
    /// changes, and clears a stale error the old family's rules produced.
    /// </summary>
    /// <param name="value">The newly selected arrival family label.</param>
    partial void OnInterArrivalDistributionChanged(string? value)
    {
        OnPropertyChanged(nameof(ModelSectionSummary));
        // A fit writes this field under _isApplyingAutoFit; an unguarded write is
        // the user choosing a family over the data (Phase 9C, D-232).
        if (!_isApplyingAutoFit)
        {
            _arrivalFamilyProvenance = FieldProvenance.UserSet;
        }

        OnPropertyChanged(nameof(ArrivalFamily));
        OnPropertyChanged(nameof(ArrivalSpreadVisible));
        OnPropertyChanged(nameof(ArrivalSpreadLabel));
        OnPropertyChanged(nameof(ArrivalSpreadWatermark));
        OnPropertyChanged(nameof(ArrivalSpreadTooltip));

        if (!ArrivalSpreadVisible)
        {
            ArrivalSpread.ClearError();
        }

        // 9A D-229: the row notations' first letter is derived from this choice.
        // Re-push it now so every row re-bases its Kendall string and rebuilds
        // ModelOptions the moment the Model-section family changes (§5.4 step 2).
        RefreshStageSourceLabels();
        RecomputeOverrideWarnings();

        OnSimulationInputChanged();
    }

    /// <summary>
    /// Validates the arrival spread on blur and leaves a cause-and-remedy message
    /// in the field's inline error channel.
    /// </summary>
    /// <remarks>
    /// The gate uses <see cref="IsArrivalSpreadValid"/> rather than this method so
    /// that Start cannot depend on whether the user happened to blur the field, and
    /// so that typing is not validated on every keystroke (FR-UI-17).
    /// </remarks>
    public void ValidateArrivalSpread()
    {
        if (!ArrivalSpreadVisible)
        {
            ArrivalSpread.ClearError();
            return;
        }

        if (!double.TryParse(ArrivalSpread.Value, out var spread) || spread <= 0)
        {
            ArrivalSpread.SetError(
                $"{ArrivalFamily} arrivals need a {ArrivalSpreadLabel.ToLowerInvariant()} greater than 0. For constant arrivals select Deterministic. " +
                $"You entered \"{ArrivalSpread.Value}\".");
            return;
        }

        if (ArrivalFamily == DistributionFamily.Uniform)
        {
            double mean = ResolveArrivalMean();
            if (spread >= mean)
            {
                ArrivalSpread.SetError(
                    $"The half-width must be less than the mean inter-arrival time of {mean:0.###} min, " +
                    $"or the distribution would include zero or negative times. You entered {spread:0.###}.");
                return;
            }
        }

        ArrivalSpread.ClearError();
    }

    /// <summary>True when the arrival spread is usable; used by the Start gate.</summary>
    private bool IsArrivalSpreadValid()
    {
        if (!ArrivalSpreadVisible)
        {
            return true;
        }

        if (!double.TryParse(ArrivalSpread.Value, out var spread) || spread <= 0)
        {
            return false;
        }

        return ArrivalFamily != DistributionFamily.Uniform || spread < ResolveArrivalMean();
    }

    /// <summary>
    /// The mean inter-arrival time the run will use, for spread validation only.
    /// </summary>
    /// <remarks>
    /// This mirrors the λ precedence the coordinator applies (manual override in
    /// either mode, then the fitted rate). It is used to reject a Uniform
    /// half-width that would put the lower bound at or below zero; the coordinator
    /// still rescales the finished spec onto the λ it actually resolved, so a
    /// disagreement here cannot silently change the simulated distribution's
    /// shape — only this early warning.
    /// </remarks>
    private double ResolveArrivalMean()
    {
        double? lambda = EffectiveLambda();
        return lambda is > 0 ? 1.0 / lambda.Value : 1.0;
    }

    /// <summary>
    /// Resolves λ exactly as the run does: a manual override (mandatory in manual
    /// mode, optional in fit mode) wins, then the fitted rate.
    /// </summary>
    /// <returns>The rate in per-minute units, or null when no source is usable.</returns>
    private double? EffectiveLambda()
    {
        if (SourceMode == DataSourceMode.EnterManually)
        {
            return double.TryParse(ManualLambda.Value, out var manual) && manual > 0
                ? ToPerMinute(ParameterMode == ParameterMode.MeanWise ? 1.0 / manual : manual, TimeUnit)
                : null;
        }

        if (ParametersIsOptionalEnabled && double.TryParse(ManualLambda.Value, out var overrideValue) && overrideValue > 0)
        {
            return ToPerMinute(ParameterMode == ParameterMode.MeanWise ? 1.0 / overrideValue : overrideValue, TimeUnit);
        }

        return Binding?.FittedArrivalRate is { } fitted && fitted > 0 ? fitted : null;
    }

    /// <summary>Significance level α for every chi-square verdict (strictly between 0 and 1; default 0.05, D-113).</summary>
    public ConfigFieldViewModel SignificanceLevel { get; } = new() { Value = "0.05" };

    /// <summary>The α the run will use: the parsed field when valid, else the default (defence in depth).</summary>
    public double SignificanceLevelForRun =>
        double.TryParse(SignificanceLevel.Value, out var alpha) && alpha is > 0 and < 1
            ? alpha
            : FitsService.DefaultAlpha;

    /// <summary>True when parameters are entered as rates (default), false when mean-wise (CONTEXT §5.6).</summary>
    [ObservableProperty]
    private bool _isRateWise = true;

    /// <summary>True when parameters are entered mean-wise (1/λ, 1/μ in minutes).</summary>
    [ObservableProperty]
    private bool _isMeanWise;

    /// <summary>Rate-wise or Mean-wise interpretation of the manual λ and per-stage μ values.</summary>
    [ObservableProperty]
    private ParameterMode parameterMode = ParameterMode.RateWise;

    /// <summary>The unit used for rate/mean input.</summary>
    [ObservableProperty]
    private TimeUnit timeUnit = TimeUnit.Minutes;

    /// <summary>The λ field's caption, restated for the chosen mode and unit (9A G6a/b).</summary>
    public string LambdaFieldLabel => LambdaFieldCaption.Label;

    /// <summary>The λ field's unit badge, restated for the chosen mode and unit (9A G6a/b).</summary>
    public string LambdaFieldUnit => LambdaFieldCaption.Unit;

    /// <summary>The comma-list μ field's caption, restated for the chosen mode and unit (9A G6b).</summary>
    public string MuFieldLabel => MuFieldCaption.Label;

    /// <summary>The comma-list μ field's unit badge, restated for the chosen mode and unit (9A G6b).</summary>
    public string MuFieldUnit => MuFieldCaption.Unit;

    private (string Label, string Unit) LambdaFieldCaption
        => FieldCaption("Manual λ", "Manual mean inter-arrival 1/λ", TimeUnit, IsMeanWise);

    private (string Label, string Unit) MuFieldCaption
        => FieldCaption("Manual μ per stage", "Manual mean service time 1/μ per stage", TimeUnit, IsMeanWise);

    /// <summary>
    /// Builds an input caption from <see cref="FittingTimeUnits"/> only. 9A owns
    /// the words on screen; 9P owns the value's unit conversion (D-240/D-242), so
    /// no string here may be a unit literal and no caller may convert a number.
    /// A rate shows the fitted rate label and a "/ unit" badge; a mean shows the
    /// plural duration and a bare unit badge, matching the radio beside it.
    /// </summary>
    /// <param name="rateName">The field name when entered rate-wise.</param>
    /// <param name="meanName">The field name when entered mean-wise.</param>
    /// <param name="unit">The configured time unit.</param>
    /// <param name="isMeanWise">Whether the mean-wise radio is selected.</param>
    /// <returns>The caption and its unit badge.</returns>
    internal static (string Label, string Unit) FieldCaption(
        string rateName, string meanName, TimeUnit unit, bool isMeanWise)
    {
        var fitting = TimeUnits.ToFitting(unit);
        return isMeanWise
            ? ($"{meanName} ({FittingTimeUnits.Label(fitting)})", FittingTimeUnits.RateUnit(fitting))
            : ($"{rateName} ({FittingTimeUnits.RateLabel(fitting)})", $"/ {FittingTimeUnits.RateUnit(fitting)}");
    }

    /// <summary>
    /// The fitted-rate labels are unit-dependent (Phase 8W): a change of the
    /// manual Time unit must restate the fitted "from data" figure in the new
    /// manual unit without waiting for the next unrelated refresh.
    /// </summary>
    partial void OnTimeUnitChanged(TimeUnit value)
    {
        RaiseUnitDependents();
        // The unit changes what the entered numbers mean, including whether a
        // Uniform arrival spread is still smaller than the mean.
        OnSimulationInputChanged();
    }

    /// <summary>
    /// Canonical rate-vs-mean flag (Phase 7A): the radio-backed booleans stay in
    /// sync with it so the single source of truth is the enum, not a pair of
    /// flags that could disagree.
    /// </summary>
    partial void OnParameterModeChanged(ParameterMode value)
    {
        IsRateWise = value == ParameterMode.RateWise;
        IsMeanWise = value == ParameterMode.MeanWise;
        RaiseUnitDependents();
        OnSimulationInputChanged();
    }

    /// <summary>
    /// Raises every label that follows the unit or the rate/mean radio, and
    /// refreshes the per-row captions with it. One method is the point: adding a
    /// unit-aware field later cannot forget to notify its label (9A §6.3).
    /// </summary>
    private void RaiseUnitDependents()
    {
        OnPropertyChanged(nameof(LambdaFieldLabel));
        OnPropertyChanged(nameof(LambdaFieldUnit));
        OnPropertyChanged(nameof(MuFieldLabel));
        OnPropertyChanged(nameof(MuFieldUnit));
        RefreshStageSourceLabels();
        // The inflow line prints a rate in the chosen unit, so it must be
        // reformatted when that unit changes (9A D-229).
        RecomputeRho();
    }

    partial void OnIsRateWiseChanged(bool value)
    {
        if (value)
        {
            IsMeanWise = false;
            ParameterMode = ParameterMode.RateWise;
        }

        RecomputeRho();
        RaiseUnitDependents();
    }

    partial void OnIsMeanWiseChanged(bool value)
    {
        if (value)
        {
            IsRateWise = false;
            ParameterMode = ParameterMode.MeanWise;
        }

        RecomputeRho();
        RaiseUnitDependents();
    }


    /// <summary>Manual arrival-rate override; blank = use the fitted value.</summary>
    public ConfigFieldViewModel ManualLambda { get; } = new();

    /// <summary>Manual per-stage service-rate override (comma separated); blank = use fitted values.</summary>
    public ConfigFieldViewModel ManualMuPerStage { get; } = new();

    /// <summary>Exit probability override; only meaningful for 2+ stages (Core contract: 0 ≤ p &lt; 1).</summary>
    public ConfigFieldViewModel PExit { get; } = new();

    /// <summary>
    /// Direct-to-Doctor probability override (D-179); only meaningful for 3+
    /// stages, because bypass skips a stage and needs one to skip.
    /// </summary>
    public ConfigFieldViewModel PBypass { get; } = new();

    /// <summary>Provenance of the p_exit override field (Phase 9C, D-233).</summary>
    private FieldProvenance _pExitProvenance = FieldProvenance.Default;

    /// <summary>Provenance of the p_bypass override field (Phase 9C, D-233).</summary>
    private FieldProvenance _pBypassProvenance = FieldProvenance.Default;

    /// <summary>Whether the stage list still belongs to the data (Phase 9C, D-236).</summary>
    private StageListProvenance _stageListProvenance = StageListProvenance.Default;

    /// <summary>Guards the load's own stage adoption so it is not read as a user edit.</summary>
    private bool _isAdoptingStages;

    /// <summary>Guards the two auto-filled fields so a fit write is not read as an edit.</summary>
    private bool _isRoutingAutoFill;

    /// <summary>Effective p_exit and which input won, shown always (Phase 9C, D-233).</summary>
    [ObservableProperty]
    private string? _pExitFitText;

    /// <summary>Deviation sentence when the owner's p_exit differs from the data's fit.</summary>
    [ObservableProperty]
    private string? _pExitOverrideWarning;

    /// <summary>Effective p_bypass and which input won, shown always (Phase 9C, D-233).</summary>
    [ObservableProperty]
    private string? _pBypassFitText;

    /// <summary>Deviation sentence when the owner's p_bypass differs from the data's fit.</summary>
    [ObservableProperty]
    private string? _pBypassOverrideWarning;

    /// <summary>
    /// Read-only utilisation per stage, computed live from the current field
    /// values (ρ = λ / (c·μ)); "—" while the data needed is not available.
    /// </summary>
    [ObservableProperty]
    private string _rhoSummary = "—";


    /// <summary>Number-of-stages input field.</summary>
    public ConfigFieldViewModel StageCount { get; } = new();

    /// <summary>Ordinal index of the next default stage name (the 4th row is "Stage 4").</summary>
    private int _nextStageNameIndex = DefaultStageNames.Length;

    /// <summary>The per-stage rows, resized live when <see cref="StageCount"/> changes.</summary>
    public ObservableCollection<StageRow> StageRows { get; } = new();

    /// <summary>
    /// Every stage's own service family, as the Input tab consumes it (Phase 8L).
    /// The one place the rows are projected into that shape, so the tab cannot
    /// diverge from the coordinator's per-stage chi-square, which reads the same
    /// families off the same rows.
    /// </summary>
    /// <remarks>
    /// Deliberately a plain computed property with no change notification: callers
    /// read it when something has already told them to re-derive (a binding change,
    /// an α change, or <see cref="StageServiceFamiliesChanged"/>), so raising a
    /// property-changed event here would only duplicate that trigger.
    /// </remarks>
    public IReadOnlyList<StageServiceFamily> StageServiceFamilies
        => StageRows.Select(row => new StageServiceFamily(row.StageName, row.ServiceFamily)).ToList();

    /// <summary>
    /// Whether the p_exit override is shown. Per spec it appears only when 2+
    /// stages are configured (an early-exit route needs at least one downstream stage).
    /// </summary>
    public bool PExitVisible => TryStageCount(out var n) && n >= 2;

    /// <summary>
    /// Whether the p_bypass override is shown. Two stages is the floor since 8R:
    /// with two stages the skipped stage is the front door, so the draw happens at
    /// the arrival event and a real fraction of patients reach the doctor without a
    /// screening record (D-189). That is the shape of the clinic capture, and the
    /// 8Q engine refused to run it at all.
    /// </summary>
    public bool PBypassVisible => TryStageCount(out var n) && n >= 2;

    /// <summary>
    /// Whether the daily admitted-load cap is shown (D-190).
    /// </summary>
    /// <remarks>
    /// Shown for both calendar run modes, because a single clinic session has a
    /// backlog at its close just as a week of sessions does. Hidden for a diagnostic
    /// trace, which has no session, no opening hours and therefore no cap — a field
    /// that is visible but silently ignored would be a lie.
    /// </remarks>
    public bool DailyCapVisible => IsSingleDay || IsMultiDay;


    /// <summary>Run-mode radio: true for a single clinic day (default).</summary>
    [ObservableProperty]
    private bool _isSingleDay = true;

    /// <summary>Run-mode radio: true for a multi-day horizon.</summary>
    [ObservableProperty]
    private bool _isMultiDay;

    /// <summary>Run-mode radio: true for the diagnostic trace run (D-105).</summary>
    [ObservableProperty]
    private bool _isDiagnosticTrace;

    /// <summary>Accounts the three radios: exactly one is checked, from <see cref="RunMode"/>.</summary>
    public RunMode ActiveRunMode => IsDiagnosticTrace ? RunMode.DiagnosticTrace
        : IsMultiDay ? RunMode.MultiDay
        : RunMode.ClinicDay;


    /// <summary>
    /// Duration labels for the diagnostic-trace run, in dropdown order, with
    /// the default first (ruling 6).
    /// </summary>
    /// <remarks>
    /// The default is 1 hour, not 15 minutes and not the old 10000-minute field.
    /// A diagnostic trace prints every event, so its cost is paid per simulated
    /// minute: the previous default produced a trace too long to read, and 15
    /// minutes was too short to show a patient completing the network. One
    /// operating session's worth of arrivals is the length that actually
    /// demonstrates the engine.
    /// </remarks>
    public IReadOnlyList<string> DurationOptions { get; } =
        new[] { "1 hour", "15 minutes", "Custom minutes…" };

    /// <summary>Currently selected diagnostic duration (ruling 6).</summary>
    [ObservableProperty]
    private DiagnosticDurationPreset duration = DiagnosticDurationPreset.OneHour;

    /// <summary>The dropdown's committed label, kept in sync with <see cref="Duration"/>.</summary>
    [ObservableProperty]
    private string durationSelection = "1 hour";

    /// <summary>Whether the custom-minutes field is shown (ruling 6).</summary>
    [ObservableProperty]
    private bool isCustomMinutesVisible;

    /// <summary>Custom arrival-window minutes, visible only for <see cref="DiagnosticDurationPreset.CustomMinutes"/>.</summary>
    [ObservableProperty]
    private ConfigFieldViewModel customMinutes = new() { Value = "10000" };

    partial void OnDurationSelectionChanged(string value)
    {
        OnPropertyChanged(nameof(HorizonSectionSummary));
        var preset = ParseDurationPreset(value);
        if (preset != Duration)
        {
            Duration = preset;
        }
    }

    partial void OnDurationChanged(DiagnosticDurationPreset value)
    {
        string label = DurationLabel(value);
        if (!string.Equals(DurationSelection, label, StringComparison.Ordinal))
        {
            DurationSelection = label;
        }

        IsCustomMinutesVisible = value == DiagnosticDurationPreset.CustomMinutes;
        OnSimulationInputChanged();
    }

    /// <summary>
    /// The diagnostic run's arrival window in minutes (ruling 6).
    /// </summary>
    /// <returns>
    /// 60 or 15 for the fixed presets; the validated field for Custom, or 0 when
    /// that field does not parse — the run then refuses at build time rather
    /// than silently simulating a default.
    /// </returns>
    public int ResolveDiagnosticMinutes() =>
        Duration switch
        {
            DiagnosticDurationPreset.OneHour => DefaultDiagnosticMinutes,
            DiagnosticDurationPreset.FifteenMinutes => 15,
            _ => int.TryParse(CustomMinutes.Value, out var minutes) && minutes >= 1 ? minutes : 0,
        };

    /// <summary>
    /// The diagnostic run's default arrival window, in minutes (D-174 ruling 6).
    /// </summary>
    /// <remarks>
    /// Also the value handed to a CALENDAR run's <c>HorizonMinutes</c>, which that
    /// mode ignores. A constant rather than a second switch: the calendar modes
    /// need *some* legal number in the record, and reusing the diagnostic default
    /// says plainly that the field is inert here. Naming it keeps a reader from
    /// wondering whether 60 is a clinic figure or a magic number.
    /// </remarks>
    public const int DefaultDiagnosticMinutes = 60;

    private static string DurationLabel(DiagnosticDurationPreset preset) =>
        preset switch
        {
            DiagnosticDurationPreset.FifteenMinutes => "15 minutes",
            DiagnosticDurationPreset.CustomMinutes => "Custom minutes…",
            _ => "1 hour",
        };

    private static DiagnosticDurationPreset ParseDurationPreset(string label) =>
        label switch
        {
            "15 minutes" => DiagnosticDurationPreset.FifteenMinutes,
            "Custom minutes…" => DiagnosticDurationPreset.CustomMinutes,
            _ => DiagnosticDurationPreset.OneHour,
        };

    /// <summary>Number of clinic days (visible only in multi-day mode).</summary>
    public ConfigFieldViewModel Days { get; } = new();

    /// <summary>
    /// Default admitted-load cap, in patients per session (D-190).
    /// </summary>
    /// <remarks>
    /// Not a bare literal scattered through the code: the field default, the
    /// watermark and the tests all read it from here so they cannot disagree about
    /// what a fresh launch shows.
    /// </remarks>
    public const string DefaultDailyCap = "85";

    /// <summary>
    /// Daily admitted-load cap: the most patients admitted to Screening in one
    /// session. Shown for both calendar run modes; blank means unlimited (D-190).
    /// </summary>
    public ConfigFieldViewModel DailyCap { get; } = new() { Value = DefaultDailyCap };

    /// <summary>First day of a multi-day run (clinic week, CONTEXT §1.1).</summary>
    [ObservableProperty]
    private string? _startDay = "Monday";

    partial void OnStartDayChanged(string? value) => OnSimulationInputChanged();

    /// <summary>Whether the Days / Start-day / Daily-cap fields are shown (multi-day mode only).</summary>
    public bool IsMultiDayViewVisible => IsMultiDay;

    /// <summary>Whether the Trace-level dropdown is shown — only in diagnostic mode (D-105).</summary>
    public bool TraceLevelVisible => IsDiagnosticTrace;

    partial void OnIsMultiDayChanged(bool value)
    {
        OnPropertyChanged(nameof(HorizonSectionSummary));
        if (value)
        {
            IsSingleDay = false;
            IsDiagnosticTrace = false;
            ValidateDays();
        }
        else
        {
            Days.ClearError();
        }

        // Daily-cap participates only in multi-day mode: leaving the mode
        // drops any stale inline error with the hidden field (D-105).
        DailyCap.ClearError();
        OnSimulationInputChanged();
    }

    partial void OnIsSingleDayChanged(bool value)
    {
        OnPropertyChanged(nameof(HorizonSectionSummary));
        if (value)
        {
            IsMultiDay = false;
            IsDiagnosticTrace = false;
            OnSimulationInputChanged();
        }
    }

    partial void OnIsDiagnosticTraceChanged(bool value)
    {
        OnPropertyChanged(nameof(HorizonSectionSummary));
        if (value)
        {
            IsSingleDay = false;
            IsMultiDay = false;
            if (IsCustomMinutesVisible)
            {
                ValidateCustomMinutes();
            }
        }
        else
        {
            CustomMinutes.ClearError();
        }
        RecomputeRho();
        OnSimulationInputChanged();
    }


    /// <summary>Random seed (default 42) — deterministic runs.</summary>
    public ConfigFieldViewModel Seed { get; } = new();

    /// <summary>Selected trace level (default Detailed).</summary>
    [ObservableProperty]
    private string? _traceLevel = "Detailed";

    partial void OnTraceLevelChanged(string? value) => OnSimulationInputChanged();


    /// <summary>
    /// Enable switch for the optional Parameters section. When off (default),
    /// the manual λ / μ / p_exit overrides are treated as not supplied (the
    /// same as empty strings) and ρ shows "—"; the run then always uses the
    /// fitted values (Phase 5).
    /// </summary>
    [ObservableProperty]
    private bool _parametersIsOptionalEnabled;

    /// <summary>
    /// Enable switch for the optional Advanced section. When off (default),
    /// the random seed defaults to 42 and the trace level to Detailed.
    /// </summary>
    [ObservableProperty]
    private bool _advancedIsOptionalEnabled;

    partial void OnParametersIsOptionalEnabledChanged(bool value)
    {
        if (!value && SourceMode == DataSourceMode.EnterManually)
        {
            // In manual mode the Parameters fields are the required input, so
            // the optional toggle may not disable them (7C.5). Force it back on.
            ParametersIsOptionalEnabled = true;
            return;
        }

        if (!value)
        {
            // An OFF optional section means its values are "not supplied":
            // any stale inline errors must go away too (D-103).
            ManualLambda.ClearError();
            ManualMuPerStage.ClearError();
            PExit.ClearError();
            PBypass.ClearError();
        }

        OnPropertyChanged(nameof(ParametersSupplied));
        OnPropertyChanged(nameof(ParametersSectionSummary));
        // Switching the channel ON is when the fit's numbers first become real
        // overrides; populate them now so the field never shows a blank that the
        // run silently replaces (Phase 9C, D-233).
        if (value)
        {
            ApplyFittedRouting();
        }
        else
        {
            RecomputeRoutingWarnings();
        }

        RecomputeRho();
        RefreshStageSourceLabels();
        OnSimulationInputChanged();
    }

    partial void OnAdvancedIsOptionalEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(AdvancedSectionSummary));
        if (!value)
        {
            Seed.ClearError();
        }

        OnPropertyChanged(nameof(EffectiveSeed));
        OnPropertyChanged(nameof(EffectiveTraceLevel));
        OnSimulationInputChanged();
    }

    /// <summary>
    /// When Parameters is OFF (and we are not in manual mode), its entries are
    /// "not supplied" — the µ comes from data only. Manual mode (7C) always
    /// supplies its λ / μ / p_exit, so the toggle is bypassed there.
    /// </summary>
    public bool ParametersSupplied =>
        ParametersIsOptionalEnabled || SourceMode == DataSourceMode.EnterManually;


    /// <summary>Whether the "2 · Model" section is expanded.</summary>
    [ObservableProperty]
    private bool _isModelSectionExpanded = true;

    /// <summary>Whether the "3 · Parameters" section is expanded.</summary>
    [ObservableProperty]
    private bool _isParametersSectionExpanded = true;

    /// <summary>Whether the "4 · Stages" section is expanded.</summary>
    [ObservableProperty]
    private bool _isStagesSectionExpanded = true;

    /// <summary>Whether the "5 · Horizon" section is expanded.</summary>
    [ObservableProperty]
    private bool _isHorizonSectionExpanded = true;

    /// <summary>Whether the "6 · Advanced" section is expanded.</summary>
    [ObservableProperty]
    private bool _isAdvancedSectionExpanded = true;

    /// <summary>Compact configuration summary shown in the collapsed Model section header.</summary>
    public string ModelSectionSummary =>
        $"{(string.IsNullOrWhiteSpace(InterArrivalDistribution) ? "Exponential" : InterArrivalDistribution)} · α = {(string.IsNullOrWhiteSpace(SignificanceLevel.Value) ? "0.05" : SignificanceLevel.Value)}";

    /// <summary>Compact configuration summary shown in the collapsed Parameters section header.</summary>
    public string ParametersSectionSummary =>
        ParametersSupplied
            ? $"{(IsMeanWise ? "Mean-wise" : "Rate-wise")} · {TimeUnit}"
            : "Off (using defaults)";

    /// <summary>Compact configuration summary shown in the collapsed Stages section header.</summary>
    public string StagesSectionSummary
    {
        get
        {
            if (StageRows.Count == 0) { return "No stages"; }
            var counts = string.Join("/", System.Linq.Enumerable.Select(StageRows, s => s.Servers.Value));
            return $"{StageRows.Count} stage{(StageRows.Count == 1 ? "" : "s")} ({counts} servers)";
        }
    }

    /// <summary>Compact configuration summary shown in the collapsed Horizon section header.</summary>
    public string HorizonSectionSummary =>
        IsDiagnosticTrace
            ? $"Diagnostic · {DurationSelection}"
            : $"Clinic day · {(string.IsNullOrWhiteSpace(Days.Value) ? "1" : Days.Value)} day(s)";

    /// <summary>Compact configuration summary shown in the collapsed Advanced section header.</summary>
    public string AdvancedSectionSummary =>
        AdvancedIsOptionalEnabled
            ? $"Seed {(string.IsNullOrWhiteSpace(Seed.Value) ? "42" : Seed.Value)}"
            : "Off (seed 42)";

    // ─── Step-wise Simulation Setup wizard (pure UI navigation) ────────────

    /// <summary>Active wizard step index: 0 = Data &amp; Source, 1 = Model &amp; Stages, 2 = Horizon &amp; Run.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStep1))]
    [NotifyPropertyChangedFor(nameof(IsStep2))]
    [NotifyPropertyChangedFor(nameof(IsStep3))]
    [NotifyPropertyChangedFor(nameof(StepHeaderLabel))]
    private int _currentSetupStep;

    /// <summary>True when Step 1 (Data &amp; Source) is active.</summary>
    public bool IsStep1 => CurrentSetupStep == 0;

    /// <summary>True when Step 2 (Model &amp; Stages) is active.</summary>
    public bool IsStep2 => CurrentSetupStep == 1;

    /// <summary>True when Step 3 (Horizon &amp; Run) is active.</summary>
    public bool IsStep3 => CurrentSetupStep == 2;

    /// <summary>Short label describing the active wizard step.</summary>
    public string StepHeaderLabel => CurrentSetupStep switch
    {
        0 => "Step 1 of 3 · Data & Source",
        1 => "Step 2 of 3 · Model & Stages",
        _ => "Step 3 of 3 · Horizon & Run",
    };

    /// <summary>Advances to the next wizard step (clamped to 2).</summary>
    [RelayCommand]
    private void NextStep()
    {
        if (CurrentSetupStep < 2) { CurrentSetupStep++; }
    }

    /// <summary>Returns to the previous wizard step (clamped to 0).</summary>
    [RelayCommand]
    private void PreviousStep()
    {
        if (CurrentSetupStep > 0) { CurrentSetupStep--; }
    }

    /// <summary>Jumps directly to the requested wizard step index ("0", "1", or "2").</summary>
    [RelayCommand]
    private void GoToStep(string stepIndex)
    {
        if (int.TryParse(stepIndex, out var index) && index is >= 0 and <= 2)
        {
            CurrentSetupStep = index;
        }
    }

    /// <summary>Collapses every configuration section to its header (Phase 8D.3).</summary>
    [RelayCommand]
    private void CollapseAll()
    {
        IsModelSectionExpanded = false;
        IsParametersSectionExpanded = false;
        IsStagesSectionExpanded = false;
        IsHorizonSectionExpanded = false;
        IsAdvancedSectionExpanded = false;
    }

    /// <summary>
    /// Copies the default service family onto every existing stage row (Phase 8K, D-150,
    /// task 8K.4) — the one and only way a default propagates to rows that already exist.
    /// </summary>
    /// <remarks>
    /// Spread parameters are cleared for the rows that lose their family, because
    /// <see cref="StageRow.ClearShapeParametersFor"/> runs from the family change and
    /// a surviving σ under a Gamma family would be read as a shape.
    /// </remarks>
    [RelayCommand]
    private void ApplyDefaultsToAllStages()
    {
        foreach (var row in StageRows)
        {
            // ApplyServiceFamily also marks the notation "Custom", because after this the
            // shorthand no longer describes the row and leaving a stale M/M/1 beside a
            // Normal family would misreport what the run will do.
            // 9A D-229: arrivals are engine-wide, so "Apply to all stages" can only
            // push the service family. The removed arrival dropdown used to write a
            // value nothing read.
            row.ApplyServiceFamily(DefaultStageServiceFamily);
        }

        RecomputeRho();
        RecomputeBlockingState();
    }

    /// <summary>Expands every configuration section (Phase 8D.3).</summary>
    [RelayCommand]
    private void ExpandAll()
    {
        IsModelSectionExpanded = true;
        IsParametersSectionExpanded = true;
        IsStagesSectionExpanded = true;
        IsHorizonSectionExpanded = true;
        IsAdvancedSectionExpanded = true;
    }


    /// <summary>True while the loaded data's detected stage count differs from the configured stage list.</summary>
    [ObservableProperty]
    private bool _isStageMismatchWarningVisible;

    /// <summary>The amber "Uploaded data has N stage(s)…" message (or empty when none).</summary>
    [ObservableProperty]
    private string _stageMismatchMessage = "";

    /// <summary>Sync-stages button: raises <see cref="SyncStagesRequested"/> (the view confirms via ThemedDialog first).</summary>
    public event EventHandler? SyncStagesRequested;

    /// <summary>Keep-stages button: raises <see cref="KeepStageMismatchRequested"/> (no destructive change, no dialog).</summary>
    public event EventHandler? KeepStageMismatchRequested;

    /// <summary>Replaces the configured stages with the data's stages (view confirms first, then calls <see cref="SyncStagesToData"/>).</summary>
    [RelayCommand]
    private void SyncStagesFromData() => SyncStagesRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Dismisses the mismatch warning for this session without changing the stage list.</summary>
    [RelayCommand]
    private void KeepCurrentStages() => KeepStageMismatchRequested?.Invoke(this, EventArgs.Empty);


    /// <summary>One-line status of the active configuration path, shown in the Simulation tab's data strip.</summary>
    [ObservableProperty]
    private string configSourceStatus = "No data: enter manually or upload in the Input tab.";

    /// <summary>The strip's full display text.</summary>
    public string ConfigSourceText => $"Data source: {ConfigSourceStatus}";

    partial void OnConfigSourceStatusChanged(string value) => OnPropertyChanged(nameof(ConfigSourceText));

    /// <summary>Alias of <see cref="IsStageMismatchWarningVisible"/> for the strip's one-line indicator.</summary>
    public bool HasStageMismatch => IsStageMismatchWarningVisible;

    partial void OnIsStageMismatchWarningVisibleChanged(bool value) => OnPropertyChanged(nameof(HasStageMismatch));

    /// <summary>Raised when the strip's "Manage input →" button asks the shell to open the Input tab.</summary>
    public event EventHandler? NavigateToInputTabRequested;

    /// <summary>Opens the Input tab (handled by <see cref="MainViewModel"/>, Phase 7D).</summary>
    [RelayCommand]
    private void NavigateToInputTab() => NavigateToInputTabRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Raised when a field's "?" icon asks the shell to open the in-program guide
    /// at a section anchor (FR-UI-18, Phase 6).
    /// </summary>
    public event EventHandler<string>? HelpRequested;

    /// <summary>Opens the guide at <paramref name="anchor"/>; handled by the shell.</summary>
    /// <param name="anchor">The guide section anchor carried by the clicked icon.</param>
    public void RequestHelp(string anchor) => HelpRequested?.Invoke(this, anchor);

    /// <summary>
    /// Unloads the current data file without resetting the configuration fields
    /// (Phase 7D: the Input tab's Clear File action). Mirrors the file-related
    /// part of <see cref="ResetToDefaults"/> and raises
    /// <see cref="DataBindingChanged"/> so the Input tab clears too.
    /// </summary>
    public void ClearLoadedFile()
    {
        ClearStalePresetError();
        Binding = null;
        LoadedFileName = null;
        LoadedFilePath = null;
        DataStatus = "No file loaded";
        IsStageMismatchWarningVisible = false;
        StageMismatchMessage = "";
        RecomputeBlockingState();
        RaiseDataBindingChanged();
    }

    /// <summary>Random seed the run will use (42 while the Advanced section is off).</summary>
    public int EffectiveSeed =>
        AdvancedIsOptionalEnabled && int.TryParse(Seed.Value, out var seed) ? seed : 42;

    /// <summary>Trace level the run will use (Detailed while the Advanced section is off).</summary>
    public string EffectiveTraceLevel => AdvancedIsOptionalEnabled ? TraceLevel ?? "Detailed" : "Detailed";


    /// <summary>
    /// True while every required field validates clean. Any inline error that
    /// would make the run meaningless (invalid p_exit, λ, μ, servers, …)
    /// disables the Start button with the field's inline error explaining why.
    /// </summary>
    [ObservableProperty]
    private bool _startIsEnabled = true;

    /// <summary>
    /// Human-readable summary of why Start is disabled (empty when it is
    /// enabled). Names the exact missing field(s) per FR-UI-9/D-128, e.g.
    /// "Cannot start: Reception has no μ, p_exit must be less than 1.".
    /// </summary>
    [ObservableProperty]
    private string _startBlockedMessage = "";

    /// <summary>
    /// True once the user has focused anything inside the configuration panel.
    /// The blocking banner is suppressed until then so a fresh launch shows no
    /// error before the user has done anything (Phase 8X). The Start gate itself
    /// is unchanged; this only controls when its explanation is painted.
    /// </summary>
    [ObservableProperty]
    private bool _hasInteracted;

    /// <summary>
    /// True while a freshly loaded file's fits are being applied (Phase 9P,
    /// D-244). The gate treats it as one more reason, worded "fitting the
    /// uploaded data", so Phase 9C can raise it around the load pass without
    /// touching the gate at all.
    /// </summary>
    /// <remarks>
    /// Phase 9P ships it at <c>false</c>; Phase 9C's
    /// <c>MainViewModel.StartAutoFitPass</c> raises it around the load pass. The
    /// hook keeps the gate edit out of the fitting phase.
    /// </remarks>
    [ObservableProperty]
    private bool _isAutoFitting;

    /// <summary>
    /// Guards the apply against its own notifications (Phase 9C, D-231). Set for
    /// the duration of <see cref="ApplyAutoFit"/>; the row-family handler checks
    /// it so one apply cannot start another fit through PropertyChanged.
    /// </summary>
    private bool _isApplyingAutoFit;

    /// <summary>Provenance of the Model section's arrival family (Phase 9C, D-232).</summary>
    private FieldProvenance _arrivalFamilyProvenance = FieldProvenance.Default;

    // Saved shapes are explicit choices even if assigning the same family did
    // not trigger a change notification before the asynchronous file fit.
    internal void RetainPresetFamilies()
    {
        _arrivalFamilyProvenance = FieldProvenance.UserSet;
        foreach (var row in StageRows)
            row.FamilyProvenance = FieldProvenance.UserSet;
    }

    /// <summary>
    /// The one sentence under the arrival-family dropdown saying what a load
    /// decided, or why it could not decide (Phase 9C, §4.3).
    /// </summary>
    [ObservableProperty]
    private string? _arrivalFitDisclosure;

    /// <summary>
    /// The deviation sentence shown when the user's inter-arrival family differs
    /// from the data's winner (Phase 9C, §4.3).
    /// </summary>
    [ObservableProperty]
    private string? _arrivalOverrideWarning;

    /// <summary>Winning arrival spec kept for `[Use the data fit]`.</summary>
    private DistributionSpec? _arrivalBestFitSpec;

    /// <summary>Winning arrival family and AIC for the Input Analysis caption (Phase 9C, D-235).</summary>
    private DataFitCaption? _arrivalDataFitCaption;

    /// <summary>
    /// The data's winners for the Input Analysis histogram captions (Phase 9C,
    /// D-235). Keyed by the file's stage names, so a renamed configured row can
    /// never put another stage's winner on a card.
    /// </summary>
    public DataFitCaptions CurrentDataFitCaptions
    {
        get
        {
            var stages = new Dictionary<string, DataFitCaption>(StringComparer.OrdinalIgnoreCase);
            if (Binding is { } binding)
            {
                for (int i = 0; i < binding.StageNames.Count; i++)
                {
                    string name = binding.StageNames[i];
                    var row = StageRows.FirstOrDefault(r =>
                        string.Equals(r.StageName, name, StringComparison.OrdinalIgnoreCase));
                    if (row?.BestFitFamily is { } family)
                    {
                        stages[name] = new DataFitCaption(family.ToString(), row.BestFitAic);
                    }
                }
            }

            return new DataFitCaptions(_arrivalDataFitCaption, stages);
        }
    }

    /// <summary>Whether a load supplied an arrival winner this button can restore (Phase 9C, D-232).</summary>
    public bool HasArrivalDataFit => _arrivalBestFitSpec is not null;

    /// <summary>
    /// Re-gates Start when a fit pass starts or finishes. Without this the reason
    /// would only appear the next time some other field happened to re-gate, which
    /// is not when the user is looking.
    /// </summary>
    /// <param name="value">True while a fit pass is running.</param>
    partial void OnIsAutoFittingChanged(bool value) => RecomputeBlockingState();

    /// <summary>
    /// The banner text: empty on a fresh launch, the real reason once the user
    /// has interacted. Bound to <c>ErrorBanner.Message</c>.
    /// </summary>
    public string StartBlockedBannerMessage => HasInteracted || _capacityWarning.Length > 0 ? StartBlockedMessage : "";

    partial void OnHasInteractedChanged(bool value) =>
        OnPropertyChanged(nameof(StartBlockedBannerMessage));

    partial void OnStartBlockedMessageChanged(string value) =>
        OnPropertyChanged(nameof(StartBlockedBannerMessage));

    private string _capacityWarning = "";

    private void UpdateCapacityWarning(string stages)
    {
        // A blank server count and a valid, stable count both have no overload
        // warning. Always recheck completeness when the preview changes.
        _capacityWarning = stages;
        RecomputeBlockingState();
    }

    private bool CanStartCalculation() => StartIsEnabled;

    /// <summary>Blur validation for the manual λ field (blank is valid — the fitted value is used).</summary>
    public void ValidateManualLambda()
    {
        var value = ManualLambda.Value;
        if (string.IsNullOrWhiteSpace(value) || (double.TryParse(value, out var lambda) && lambda > 0))
        {
            ManualLambda.ClearError();
        }
        else
        {
            ManualLambda.SetError($"Manual λ must be a positive number. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the manual μ field (comma-separated positives; blank is valid).</summary>
    public void ValidateManualMuPerStage()
    {
        var value = ManualMuPerStage.Value;
        if (string.IsNullOrWhiteSpace(value) || AllPartsPositive(value))
        {
            ManualMuPerStage.ClearError();
        }
        else
        {
            ManualMuPerStage.SetError(
                $"Enter comma-separated positive rates, e.g. 0.8, 0.6, 0.4. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>
    /// Blur validation for p_exit. The Core contract is 0 ≤ p &lt; 1 — the GUI
    /// matches it exactly: empty is valid, anything outside [0,1) is an error
    /// (D-XXX — see DECISIONS.md).
    /// </summary>
    public void ValidatePExit()
    {
        var value = PExit.Value;
        if (string.IsNullOrWhiteSpace(value))
        {
            PExit.ClearError();
        }
        else if (!double.TryParse(value, out var pExit) || pExit < 0)
        {
            PExit.SetError("Enter a number between 0 and 1 (exclusive).");
        }
        else if (pExit >= 1)
        {
            PExit.SetError($"Exit probability must be less than 1. You entered {pExit}.");
        }
        else
        {
            PExit.ClearError();
        }

        RecomputeBlockingState();
    }

    /// <summary>
    /// Blur validation for p_bypass. Same [0, 1) contract as p_exit — the engine
    /// draws U once per completion and bypasses when U &lt; p, so a probability of
    /// exactly 1 is a configuration mistake rather than a routing rule (D-179).
    /// </summary>
    public void ValidatePBypass()
    {
        var value = PBypass.Value;
        if (string.IsNullOrWhiteSpace(value))
        {
            PBypass.ClearError();
        }
        else if (!double.TryParse(value, out var pBypass) || pBypass < 0)
        {
            PBypass.SetError("Enter a number between 0 and 1 (exclusive).");
        }
        else if (pBypass >= 1)
        {
            PBypass.SetError($"Bypass probability must be less than 1. You entered {pBypass}.");
        }
        else
        {
            PBypass.ClearError();
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the number-of-stages field (integer 1–3).</summary>
    public void ValidateStageCount()
    {
        var value = StageCount.Value;
        if (TryStageCount(out var n) && n is >= 1 and <= 3)
        {
            StageCount.ClearError();
        }
        else
        {
            StageCount.SetError($"Number of stages must be between 1 and 3. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the custom diagnostic minutes field (integer ≥ 1; D-174).</summary>
    public void ValidateCustomMinutes()
    {
        var value = CustomMinutes.Value;
        if (int.TryParse(value, out var n) && n >= 1)
        {
            CustomMinutes.ClearError();
        }
        else
        {
            CustomMinutes.SetError($"Duration must be a whole number of minutes above 0. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the horizon days field (integer ≥ 1).</summary>
    public void ValidateDays()
    {
        var value = Days.Value;
        if (int.TryParse(value, out var n) && n >= 1)
        {
            Days.ClearError();
        }
        else
        {
            Days.SetError($"Operating days must be a whole number of at least 1. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the optional daily cap (integer ≥ 1; blank = unlimited).</summary>
    public void ValidateDailyCap()
    {
        var value = DailyCap.Value;
        if (string.IsNullOrWhiteSpace(value) || (int.TryParse(value, out var n) && n >= 1))
        {
            DailyCap.ClearError();
        }
        else
        {
            DailyCap.SetError($"Daily cap must be a whole number of at least 1. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>
    /// Blur validation for α (D-113): any parseable number strictly inside
    /// (0, 1). α is a required Model field, not an optional-section one, so it
    /// participates in Start gating unconditionally.
    /// </summary>
    public void ValidateSignificanceLevel()
    {
        var value = SignificanceLevel.Value;
        if (!double.TryParse(value, out var alpha))
        {
            SignificanceLevel.SetError("Enter a number between 0 and 1.");
        }
        else if (alpha <= 0 || alpha >= 1)
        {
            SignificanceLevel.SetError($"Significance level must be strictly between 0 and 1. You entered {alpha}.");
        }
        else
        {
            SignificanceLevel.ClearError();
        }

        RecomputeBlockingState();
    }

    /// <summary>Blur validation for the random seed (any integer).</summary>
    public void ValidateSeed()
    {
        var value = Seed.Value;
        if (int.TryParse(value, out _))
        {
            Seed.ClearError();
        }
        else
        {
            Seed.SetError($"Random seed must be a whole number. You entered \"{value}\".");
        }

        RecomputeBlockingState();
    }

    /// <summary>
    /// The analysed binding for the last loaded file, or null. The run reads
    /// its fitted λ / μ / p_exit from here when a manual value is absent
    /// (D-104); the results panel previews the same dataset.
    /// </summary>
    public DataBindingResult? Binding { get; private set; }

    /// <summary>
    /// Raised whenever <see cref="Binding"/> changes — a file was loaded or the
    /// config was reset. Subscribers (the Input Analysis tab) re-derive their
    /// charts from the new binding (Phase 6C, 6c.2).
    /// </summary>
    public event EventHandler? DataBindingChanged;

    internal event Action? RunInputChanged;

    /// <summary>
    /// Raised after a configuration input changes so the shell can drop a
    /// refusal banner that described the previous configuration.
    /// </summary>
    public event EventHandler? SimulationInputChanged;

    /// <summary>
    /// Raised when any stage row's <see cref="StageRow.ServiceFamily"/> changes
    /// (Phase 8L). The Input tab's per-stage chi-square is computed against each
    /// stage's own family, so it has to be re-derived when that changes — and
    /// nothing else in this class re-raises a panel-level notification for a row edit.
    /// </summary>
    public event EventHandler? StageServiceFamiliesChanged;

    /// <summary>
    /// Reads the MLE-vs-window λ choice owned by <see cref="MainViewModel"/>
    /// (D-173, ruling 7). Set once by the shell; null in standalone unit tests.
    /// </summary>
    /// <remarks>
    /// A delegate rather than a property so this panel stores no second copy of
    /// the choice — see <c>SelectedLambdaSource()</c>.
    /// </remarks>
    public Func<LambdaSource>? LambdaSourceAccessor { get; set; }

    internal void RaiseDataBindingChanged() => DataBindingChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Applies a loaded data file: the view resolves the picker path, this
    /// method analyses the file (load, validate, fit λ / μ / p_exit) and
    /// reports the outcome.
    /// </summary>
    /// <param name="filePath">Absolute path to an .xlsx or .csv patient file.</param>
    public void ApplyLoadedFile(string filePath)
    {
        ClearStalePresetError();
        Binding = DataAnalyzer.Analyze(filePath);
        LoadedFileName = Path.GetFileName(filePath);
        LoadedFilePath = filePath;
        if (Binding.IsUsable)
        {
            DataStatus = $"Loaded {Binding.DataSet!.RowCount} rows from {LoadedFileName}";
        }
        else if (Binding.ErrorMessage is not null)
        {
            Log.Warning("Data file could not be used: {Path}", filePath);
            LoadedFileName = null;
            LoadedFilePath = null;
            DataStatus = $"Could not load file: {Path.GetFileName(filePath)}";
        }
        else
        {
            DataStatus = $"Loaded {Binding.DataSet!.RowCount} rows — {Binding.Issues.Count} issue(s) to review";
        }

        // Phase 9C.5 (D-232): a μ marked Fitted belongs to the PREVIOUS file. On a
        // new load it becomes a default so 9P's resolver can take this file's fit;
        // a UserSet value is the owner's override and is deliberately kept. This
        // only moves provenance — the μ itself is still resolved by ResolveMu.
        AdoptStagesFromDataIfDefault();

        foreach (var row in StageRows)
        {
            if (row.MuProvenance == MuProvenance.Fitted)
            {
                row.MuProvenance = MuProvenance.Default;
            }

            row.FittedMuPerMinute = FittedRateFor(row.StageName);
        }

        // Phase 9C.6: disclose the effective routing always; fill the fields
        // themselves only when the Parameters channel will actually use them.
        ApplyFittedRouting();
        RecomputeRoutingWarnings();
        RefreshStageSourceLabels();
        RecomputeStagesMismatch();
        RecomputeOverrideWarnings();
        // A usable file can complete fit mode, so the gate must re-evaluate
        // immediately (7C.6); an unusable one keeps Start blocked.
        RecomputeBlockingState();
        RaiseDataBindingChanged();
    }

    /// <summary>
    /// Adopts the loaded file's stage names and count while the list is still
    /// the data's own (Phase 9C, D-236). Once the owner edits a count, renames a
    /// row or presses *Sync stages to data*, the list is theirs and a load keeps
    /// it, naming the uncovered stages instead of deleting them silently.
    /// </summary>
    private void AdoptStagesFromDataIfDefault()
    {
        if (_stageListProvenance != StageListProvenance.Default
            || Binding is not { IsUsable: true }
            || Binding.StageNames is not { Count: > 0 } names
            || names.Count != StageRows.Count)
        {
            // The count is the owner's explicit decision today (the mismatch
            // warning + "Sync stages to data" path); only the names of an
            // already-matching list follow the data. See B-013.
            return;
        }

        _isAdoptingStages = true;
        try
        {
            // Rename in place. Clearing and rebuilding the rows would discard
            // the μ/family provenance an owner already set on a row — the 9C.5
            // demotion and UserSet-kept rules live on those objects (D-232).
            for (int i = 0; i < names.Count; i++)
            {
                StageRows[i].StageName = names[i];
            }
        }
        finally
        {
            _isAdoptingStages = false;
        }
    }

    /// <summary>
    /// Compares the detected stage count from the loaded data with the
    /// configured stage list and shows the amber warning (or clears it) when
    /// they differ (5d.3, D-114). A mismatch means some stage has no service
    /// rate — the run would be refused until it is resolved.
    /// </summary>
    private void RecomputeStagesMismatch()
    {
        if (Binding is not { IsUsable: true })
        {
            IsStageMismatchWarningVisible = false;
            StageMismatchMessage = "";
            return;
        }

        int configured = StageRows.Count;
        int detected = Binding.StageNames.Count;
        string names = string.Join(", ", Binding.StageNames);

        // Phase 9C.6/D-236: name the consequence on the exact row that has no
        // timings, so a mismatch is not a single banner the user has to map onto
        // their own list by eye. A row the data covers has no warning.
        foreach (var row in StageRows)
        {
            row.DataCoverageWarning = Binding.StageNames.Any(n =>
                string.Equals(n, row.StageName, StringComparison.OrdinalIgnoreCase))
                ? null
                : $"⚠ No data for this stage: {row.StageName}. The run has no fitted μ for it.";
        }

        if (detected < configured)
        {
            StageMismatchMessage =
                $"⚠ Uploaded data has {detected} stage(s) — {names}, but {configured} stage(s) are configured. " +
                "Configured stages not covered by the data will have no service rate.";
            IsStageMismatchWarningVisible = true;
        }
        else if (detected > configured)
        {
            StageMismatchMessage =
                $"⚠ Uploaded data has {detected} stage(s) — {names}, but {configured} stage(s) are configured. " +
                "Extra stages in the data will be ignored. Use “Sync stages to data” to append them.";
            IsStageMismatchWarningVisible = true;
        }
        else
        {
            IsStageMismatchWarningVisible = false;
            StageMismatchMessage = "";
        }
    }

    /// <summary>
    /// Replaces the configured stage list with the stages detected in the
    /// loaded data (names and count). Called by the code-behind after the user
    /// confirms the themed dialog (5d.3).
    /// </summary>
    public void SyncStagesToData()
    {
        if (Binding?.StageNames is not { Count: > 0 and <= 3 } names)
        {
            return;
        }

        _isAdoptingStages = true;
        try
        {
            StageCount.Value = names.Count.ToString();
            StageRows.Clear();
            EnsureStageCount(names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                StageRows[i].StageName = names[i];
            }
        }
        finally
        {
            _isAdoptingStages = false;
        }

        // An explicit sync is the owner's choice, so future loads keep this list.
        _stageListProvenance = StageListProvenance.UserSet;
        RefreshStageSourceLabels();
        // The rows were just renamed to the data's stages; the gate must see the
        // new names before deciding whether every stage has a μ (7C.6).
        RecomputeBlockingState();
        IsStageMismatchWarningVisible = false;
        StageMismatchMessage = "";
        Log.Information("Stages synced to the loaded data: {Stages}", string.Join(", ", names));
    }

    /// <summary>
    /// Copies recorded historical server counts into the Stages section's Servers
    /// fields (Phase 8Q.1, rulings 6, D-178).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>These are different numbers and this is the only place they meet.</b> The
    /// Input tab's counts are a recollection about the clinic as it was when the
    /// data was recorded, and they drive the historical-utilisation readout. The
    /// Stages section's counts are a decision about the model the simulation will
    /// run. Seeding is a one-way copy made once, when the user asks for it, and it
    /// is never re-applied: editing the Input tab afterwards does not rewrite
    /// Stages, so a hand-tuned configuration cannot be overwritten by a later
    /// visit to a historical field.
    /// </para>
    /// <para>
    /// Stages whose name matches no recorded count are left alone rather than
    /// reset, and a recorded count with no matching row is reported as skipped.
    /// Silently writing a 1 over a configured 3 would be the one outcome the
    /// separation exists to prevent.
    /// </para>
    /// </remarks>
    /// <param name="counts">Stage name → recorded server count.</param>
    /// <returns>The number of Stages rows written.</returns>
    public int SeedServerCountsFromHistory(IReadOnlyDictionary<string, int> counts)
    {
        ArgumentNullException.ThrowIfNull(counts);

        if (counts.Count == 0)
        {
            return 0;
        }

        int applied = 0;
        var unmatched = new List<string>();

        foreach (var row in StageRows)
        {
            if (counts.TryGetValue(row.StageName, out int servers) && servers >= 1)
            {
                row.Servers.Value = servers.ToString();
                applied++;
            }
            else if (!counts.ContainsKey(row.StageName))
            {
                unmatched.Add(row.StageName);
            }
        }

        // A recorded count the Stages section has no row for is worth saying out
        // loud: the user recorded a stage the model does not have.
        foreach (string stage in counts.Keys)
        {
            if (!StageRows.Any(r => string.Equals(r.StageName, stage, StringComparison.OrdinalIgnoreCase)))
            {
                Log.Warning(
                    "Recorded server count for {Stage} did not seed any Stages row — the "
                  + "configured stages do not include it.",
                    stage);
            }
        }

        if (unmatched.Count > 0)
        {
            Log.Information(
                "Stages left unchanged while seeding server counts (no recorded count): {Stages}",
                string.Join(", ", unmatched));
        }

        // The gate reads every stage's fields, so it has to re-evaluate after the
        // write (7C.6, same reason SyncStagesToData does).
        RecomputeBlockingState();

        Log.Information(
            "Seeded simulation server counts from recorded historical counts: {Applied} of {Total} rows",
            applied,
            StageRows.Count);

        return applied;
    }

    /// <summary>Dismisses the stage-data mismatch warning for the rest of the session (5d.3).</summary>
    public void DismissStageMismatchWarning()
    {
        IsStageMismatchWarningVisible = false;
        StageMismatchMessage = "";
    }

    /// <summary>
    /// Resets every configuration field to its factory default (FR-UI-21: no
    /// session auto-restore, no last-used values). Called after the user
    /// confirms the "Clear All" themed dialog.
    /// </summary>
    public void ResetToDefaults()
    {
        PriorityEnabled = false;
        PriorityWeights = "0.2,0.3,0.5";
        ImportPriorityWeights = false;
        HasInteracted = false;
        // Clear All is a full return to the launch state, so the preset
        // selection and its status line go back to "(none)" as well. A
        // "Loaded preset…" or missing-file message left on screen would
        // describe a configuration that no longer exists.
        _suppressPresetSelection = true;
        try
        {
            SelectedPresetName = NoPresetLabel;
        }
        finally
        {
            _suppressPresetSelection = false;
        }
        SetPresetStatus("", isError: false);
        DataStatus = "No file loaded";
        LoadedFileName = null;
        LoadedFilePath = null;
        Binding = null;
        // Reset the source mode first: while EnterManually is active the
        // Parameters toggle is locked on, so it must be cleared from fit mode.
        SourceMode = DataSourceMode.FitFromData;
        InterArrivalDistribution = "Exponential";
        // Phase 9C (D-232): Clear All is the return to "no provenance decision".
        _arrivalFamilyProvenance = FieldProvenance.Default;
        _arrivalBestFitSpec = null;
        _arrivalDataFitCaption = null;
        OnPropertyChanged(nameof(HasArrivalDataFit));
        ArrivalFitDisclosure = null;
        ArrivalOverrideWarning = null;
        // Phase 8L: the old reset wrote the deleted global `ServiceDistribution`
        // string. The value that actually matters is the one new stages are seeded
        // from, so that is what goes back to its default.
        DefaultStageServiceFamily = DistributionFamily.Exponential;
        SignificanceLevel.Value = "0.05";
        IsRateWise = true;
        IsMeanWise = false;
        ParameterMode = ParameterMode.RateWise;
        TimeUnit = TimeUnit.Minutes;
        ManualLambda.Value = "";
        ManualMuPerStage.Value = "";
        _isRoutingAutoFill = true;
        try
        {
            PExit.Value = "";
            PBypass.Value = "";
        }
        finally
        {
            _isRoutingAutoFill = false;
        }
        _pExitProvenance = FieldProvenance.Default;
        _pBypassProvenance = FieldProvenance.Default;
        PExitFitText = null;
        PBypassFitText = null;
        PExitOverrideWarning = null;
        PBypassOverrideWarning = null;
        IsStageMismatchWarningVisible = false;
        StageMismatchMessage = "";
        ParametersIsOptionalEnabled = false;
        AdvancedIsOptionalEnabled = false;
        Seed.Value = "42";
        TraceLevel = "Detailed";
        IsMultiDay = false;
        IsDiagnosticTrace = false;
        IsSingleDay = true;
        StartDay = "Monday";
        Duration = DiagnosticDurationPreset.OneHour;
        CustomMinutes.Value = "10000";
        Days.Value = "1";
        DailyCap.Value = DefaultDailyCap;

        foreach (var field in AllFieldErrors())
        {
            field.ClearError();
        }

        _stageListProvenance = StageListProvenance.Default;
        _isAdoptingStages = true;
        try
        {
            StageRows.Clear();
            EnsureStageCount(DefaultStages);
            StageCount.Value = DefaultStages.ToString();
        }
        finally
        {
            _isAdoptingStages = false;
        }
        RefreshStageSourceLabels();
        RecomputeRho();
        RecomputeBlockingState();
        RaiseDataBindingChanged();
    }

    private IEnumerable<ConfigFieldViewModel> AllFieldErrors()
    {
        yield return ManualLambda;
        yield return ManualMuPerStage;
        yield return PExit;
        // Phase 9P (D-244): p_bypass had an inline error channel and a blur
        // validator but was missing here, so an invalid p_bypass could disable
        // Start without being cleared on reset or named in the banner.
        yield return PBypass;
        yield return SignificanceLevel;
        yield return ArrivalSpread;
        yield return StageCount;
        yield return Days;
        yield return DailyCap;
        yield return CustomMinutes;
        yield return Seed;
        foreach (var row in StageRows)
        {
            yield return row.Servers;
        }
    }

    /// <summary>
    /// Raises every visibility flag that depends on the number of stages. G3:
    /// both routing overrides need a downstream stage, so a single raise point
    /// prevents one of them being left on screen when the count drops below two.
    /// </summary>
    private void RaiseStageCountDependents()
    {
        OnPropertyChanged(nameof(PExitVisible));
        OnPropertyChanged(nameof(PBypassVisible));
    }

    private void OnSimulationInputChanged()
    {
        RecomputeBlockingState();
        SimulationInputChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnStageCountEdited()
    {
        if (!_isAdoptingStages)
        {
            _stageListProvenance = StageListProvenance.UserSet;
        }

        if (TryStageCount(out var n) && n is >= 1 and <= 3)
        {
            EnsureStageCount(n);
        }

        RaiseStageCountDependents();
        RecomputeStagesMismatch();
        RecomputeRho();
        OnSimulationInputChanged();
    }

    private bool TryStageCount(out int count) => int.TryParse(StageCount.Value, out count);

    /// <summary>
    /// Grows/shrinks <see cref="StageRows"/> to <paramref name="count"/>,
    /// creating (or discarding) rows at the end. Created rows get the default
    /// names (Reception / Screening / Doctor then "Stage N").
    /// </summary>
    private void EnsureStageCount(int count)
    {
        while (StageRows.Count < count)
        {
            var index = StageRows.Count;
            var name = index < DefaultStageNames.Length
                ? DefaultStageNames[index]
                : $"Stage {index + 1}";
            // Phase 8K (D-150, task 8K.4): new rows start from the defaults, not from a
            // hardcoded family. Read once per row so a row keeps the default that was
            // current when it was created.
            var row = new StageRow
            {
                ShowPriorityDiscipline = PriorityEnabled,
                StageName = name,
                ArrivalFamily = DefaultStageArrivalFamily,
                ServiceFamily = DefaultStageServiceFamily,
            };
            row.Servers.ValueChanged += (_, _) =>
            {
                RunInputChanged?.Invoke();
                OnPropertyChanged(nameof(StagesSectionSummary));
                RecomputeRho();
                OnSimulationInputChanged();
            };
            // Blur validation changes the field's error flag without changing
            // its value; the gate and its banner must follow that transition too.
            row.Servers.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ConfigFieldViewModel.HasError))
                {
                    RecomputeBlockingState();
                }
            };
            // A manual per-stage μ edit changes ρ and Start readiness (7C.4/7C.6),
            // and it decides the value's provenance: a number typed while a fit
            // exists is an override, a number typed before any data was loaded is a
            // fallback the fit may take over (Phase 9P, D-242).
            row.MuValueChanged += (_, _) =>
            {
                if (row.MuProvenance == MuProvenance.UserSet
                    && !(FittedRateFor(row.StageName) is > 0))
                {
                    row.MuProvenance = MuProvenance.Default;
                }

                RefreshStageSourceLabels();
                RecomputeRho();
                RecomputeOverrideWarnings();
                OnSimulationInputChanged();
            };
            // G/G/c asks for a family to be chosen from the data. Only this class knows
            // whether a file is loaded and can reach its samples, so the row asks and
            // the answer is applied here (Phase 8K, D-151).
            row.AutoFitRequested += (_, _) => HandleAutoFitRequested(row);
            // Phase 8L: forward a row's family change to panel level. The Input tab
            // tests each stage's samples against that stage's own family, so it must
            // refresh when the user picks a different one. Subscribing to the row's
            // own PropertyChanged is the least of the three options here: the row has
            // no semantic "family changed" event (it has AutoFitRequested, which means
            // the opposite direction), and nothing else in this class re-raises for a
            // row edit. Row and panel end up mutually referenced, which the collector
            // reclaims together — the same shape as the ValueChanged subscriptions above.
            row.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is nameof(StageRow.StageName) or nameof(StageRow.ServiceFamily)
                    or nameof(StageRow.ServiceStdDev) or nameof(StageRow.ServiceShape) or nameof(StageRow.ServiceSpread)
                    or nameof(StageRow.MuValue) or nameof(StageRow.Discipline))
                {
                    RunInputChanged?.Invoke();
                }

                if (args.PropertyName is nameof(StageRow.StageName) or nameof(StageRow.ServiceFamily)
                    or nameof(StageRow.ServiceStdDev) or nameof(StageRow.ServiceShape) or nameof(StageRow.ServiceSpread))
                {
                    RecomputeRho();
                }

                if (args.PropertyName == nameof(StageRow.StageName) && !_isAdoptingStages)
                {
                    // A rename is an explicit statement that this list is the
                    // owner's, not the data's (Phase 9C, D-236).
                    _stageListProvenance = StageListProvenance.UserSet;
                    RecomputeStagesMismatch();
                    // The Start-blocked message names stages, and a refusal banner
                    // describes the old configuration; both must follow the rename.
                    OnSimulationInputChanged();
                }

                if (args.PropertyName == nameof(StageRow.ServiceFamily))
                {
                    // Our own write during ApplyAutoFit; the caller syncs once when
                    // the whole report has landed (Phase 9C, D-231).
                    if (_isApplyingAutoFit)
                    {
                        return;
                    }

                    StageServiceFamiliesChanged?.Invoke(this, EventArgs.Empty);
                    // The spread caption switches between σ and w with the family.
                    RefreshStageSourceLabels();
                    RecomputeOverrideWarnings();
                    // A family edit is a configuration change: re-gate Start and
                    // drop a refusal banner that described the previous shape.
                    OnSimulationInputChanged();
                }

                if (args.PropertyName is nameof(StageRow.ServiceStdDev)
                    or nameof(StageRow.ServiceShape)
                    or nameof(StageRow.ServiceSpread))
                {
                    if (!_isApplyingAutoFit)
                    {
                        OnSimulationInputChanged();
                    }
                }
            };
            StageRows.Add(row);
        }

        while (StageRows.Count > count)
        {
            StageRows.RemoveAt(StageRows.Count - 1);
        }

        RaiseStageCountDependents();
        RefreshStageSourceLabels();
        RecomputeRho();
        RecomputeBlockingState();
    }

    /// <summary>
    /// Live utilisation per stage: ρ = λ / (c·μ), using the same sources the run
    /// will use (5d.1, 7C): in manual mode the entered λ and per-stage μ; in fit
    /// mode the fitted values (with the comma-list / per-stage fallback). A stage
    /// missing an input shows as "—".
    /// </summary>
    private void RefreshNetworkPreview(NetworkTopology? topology)
    {
        if (!TryStageCount(out var count) || count is < 1 or > 3 || count != StageRows.Count)
        {
            NetworkPreview = new(Array.Empty<ClinicNetworkNode>(), "Enter a valid stage count (1–3).");
            return;
        }

        var nodes = new List<ClinicNetworkNode> { new("Arrival", "External stream", true) };
        foreach (var row in StageRows)
        {
            string name = string.IsNullOrWhiteSpace(row.StageName) ? "Unnamed stage" : row.StageName;
            string servers = int.TryParse(row.Servers.Value, out var n) && n > 0
                ? $"{n} server{(n == 1 ? "" : "s")}" : "Servers pending";
            nodes.Add(new(name, servers, true));
        }
        nodes.Add(new("Exit", "Leaves clinic", false));

        string routing = topology is null
            ? "Routing and load pending — complete the required model inputs."
            : string.Join("  •  ", new[]
            {
                topology.ExitStageIndex >= 0
                    ? $"Early exit after {topology.StageSpecs[topology.ExitStageIndex].Name}: {topology.ExitProbability:P1}"
                    : "No probabilistic early exit",
                topology.BypassEnabled
                    ? $"Skip {topology.StageSpecs[topology.BypassStageIndex].Name} → {topology.StageSpecs[topology.BypassDestinationIndex].Name}: {topology.BypassProbability:P1}"
                    : "No bypass"
            });
        NetworkPreview = new(nodes, routing);
    }

    private void RecomputeRho()
    {
        // Phase 9P (D-243): one topology, two consumers. The preview asks the same
        // NetworkTopology the run builds, so the number beside "Utilisation ρ" cannot
        // disagree with the number in the results table. Before 9P this method
        // recomputed λ / (c·μ) per stage from the front-door λ, which ignored p_exit
        // and p_bypass and showed Screening and Doctor as busier than they are.
        bool hasTopology = TryBuildPreviewTopology(out var topology);
        RefreshNetworkPreview(topology);
        if (!hasTopology)
        {
            RhoSummary = "—";
            UpdateCapacityWarning("");
            foreach (var row in StageRows)
            {
                row.PreviewLoad = null;
                row.InflowLabel = "Inflow λᵢ = —   ρᵢ = —";
            }

            return;
        }

        // Compare unrounded loads, including routing and any active session cap.
        var overloaded = StageRows
            .Select((row, i) => (row.StageName, Load: topology!.RhoFor(i)))
            .Where(stage => stage.Load >= 1)
            .Select(stage => $"{stage.StageName} ({stage.Load:0.#%}) ρ = {stage.Load:0.###}");
        UpdateCapacityWarning(string.Join(", ", overloaded));

        RhoSummary = string.Join(
            "   ",
            StageRows.Select((row, i) => $"{row.StageName}: {topology!.RhoFor(i):0.00}"));

        // 9A D-229: give the derived per-stage λ a home on the row itself. Both
        // numbers are read from 9P's topology — 9A formats, it never computes.
        string rateLabel = FittingTimeUnits.RateLabel(TimeUnits.ToFitting(TimeUnit));
        for (int i = 0; i < StageRows.Count; i++)
        {
            StageRows[i].PreviewLoad = topology!.RhoFor(i);
            StageRows[i].InflowLabel =
                $"Inflow λᵢ = {DescribeFittedRate(topology!.EffectiveArrivalRate(i))} ({rateLabel})   ρᵢ = {topology.RhoFor(i):0.00}";
        }
    }

    /// <summary>
    /// Builds the <see cref="NetworkTopology"/> the run would build, for the live ρ
    /// preview only (Phase 9P, D-243).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every value here comes from the same resolver the run uses
    /// (<see cref="ResolveMu"/>, <see cref="EffectiveLambda"/>,
    /// <see cref="SimulationCoordinator.ResolveExitProbability"/>'s order and the
    /// daily-cap arithmetic the coordinator applies). Nothing is re-derived: if a
    /// number is wanted that the topology does not expose, the topology gains it.
    /// </para>
    /// <para>
    /// It runs on every keystroke, so a half-typed form must render "—" rather than
    /// throw. Every parse is guarded, the spec is built with
    /// <c>reportErrors: false</c> so a keystroke cannot paint a blur-time error
    /// (FR-UI-17), and the constructor is wrapped because a half-typed probability
    /// or an out-of-range value can still reach it.
    /// </para>
    /// </remarks>
    /// <param name="topology">The preview topology, or null when the form is incomplete.</param>
    /// <returns>True when a topology could be built.</returns>
    private bool TryBuildPreviewTopology(out NetworkTopology? topology)
    {
        topology = null;

        if (!TryStageCount(out var stageCount) || stageCount != StageRows.Count)
        {
            return false;
        }

        double? arrivalRate = EffectiveLambda();
        if (!(arrivalRate is > 0))
        {
            return false;
        }

        var specs = new List<StageSpec>(stageCount);
        for (int i = 0; i < StageRows.Count; i++)
        {
            var row = StageRows[i];
            if (string.IsNullOrWhiteSpace(row.StageName) || !int.TryParse(row.Servers.Value, out var servers) || servers < 1)
            {
                return false;
            }

            double? mu = ResolveMu(row, i).PerMinute;
            if (!(mu is > 0))
            {
                return false;
            }

            DistributionSpec? spec = BuildSpec(row, mu, TimeUnit, reportErrors: false);
            if (spec is null)
            {
                return false;
            }

            specs.Add(new StageSpec(row.StageName, servers, mu.Value, spec));
        }

        // Same routing resolution order as the run: a typed override wins, then the
        // value fitted from the file, then the documented defaults. The preview must
        // not invent its own fallback, or a blank field would preview a different run
        // from the one Start would launch.
        double exitProbability = ResolvePreviewExitProbability();
        bool hasDownstreamStage = stageCount >= 2;
        if (exitProbability >= 1.0 && hasDownstreamStage)
        {
            // The run refuses this outright (5-F); a refused run has no ρ to show.
            return false;
        }

        double routingExitProbability = hasDownstreamStage ? exitProbability : 0.0;
        double bypassProbability = ResolvePreviewBypassProbability();
        double routingBypassProbability = hasDownstreamStage ? bypassProbability : 0.0;

        int exitStageIndex = SimulationParameters.ExitStageIndexFor(stageCount, routingExitProbability);
        int bypassStageIndex = SimulationParameters.BypassStageIndexFor(stageCount, routingBypassProbability);
        int bypassDestinationIndex = SimulationParameters.BypassDestinationIndexFor(stageCount, routingBypassProbability);

        // The cap is admitted load (D-190), so the preview has to apply it or it
        // would show uncapped ρ while the run caps. DiagnosticTrace has no session
        // and no gate, exactly as in the coordinator.
        _ = Enum.TryParse<DayOfWeek>(StartDay, ignoreCase: true, out var previewStartDay);
        var calendar = IsDiagnosticTrace ? null : new ClinicCalendar(startDayOfWeek: previewStartDay);
        double sessionMinutes = calendar?.OpenDurationMinutes ?? 0;
        int? dailyCap = int.TryParse(DailyCap.Value, out var cap) && cap >= 1 ? cap : null;
        double? capRate = dailyCap is { } admitted && sessionMinutes > 0
            ? admitted / sessionMinutes
            : null;
        int capStageIndex = capRate is null
            ? -1
            : routingBypassProbability > 0 ? bypassStageIndex : 0;

        try
        {
            topology = new NetworkTopology(
                arrivalRate.Value, specs,
                exitStageIndex, routingExitProbability,
                routingBypassProbability, bypassStageIndex, bypassDestinationIndex,
                capRate, capStageIndex,
                arrivalDistribution: null);
            return true;
        }
        catch (ArgumentException ex)
        {
            // Half-typed input must not throw from a property getter. Logged at Debug
            // because this fires while the user is still typing, not as a fault.
            Log.Debug(ex, "ρ preview skipped: the form does not yet form a valid topology");
            topology = null;
            return false;
        }
    }

    /// <summary>
    /// The exit probability the run would use, resolved in the coordinator's order
    /// for the preview (Phase 9P, D-243).
    /// </summary>
    /// <returns>Override, else fitted p_exit, else the documented default.</returns>
    private double ResolvePreviewExitProbability()
    {
        // The override counts only while the Parameters section supplies it, which
        // is exactly what TryBuildRunParameters decides for PExitOverride. Reading
        // the field regardless would preview a routing the run never uses when the
        // optional section is switched off.
        if (ParametersSupplied
            && double.TryParse(PExit.Value, out var manual)
            && manual >= 0 && manual < 1)
        {
            return manual;
        }

        return Binding?.FittedExitProbability
            ?? SimulationCoordinator.DefaultExitProbability;
    }

    /// <summary>
    /// The bypass probability the run would use, resolved in the coordinator's order
    /// for the preview (Phase 9P, D-243).
    /// </summary>
    /// <returns>Override, else fitted p_bypass, else off.</returns>
    private double ResolvePreviewBypassProbability()
    {
        if (ParametersSupplied
            && double.TryParse(PBypass.Value, out var manual)
            && manual >= 0 && manual < 1)
        {
            return manual;
        }

        return Binding?.FittedBypassProbability ?? 0.0;
    }

    /// <summary>
    /// Always-on disclosures for the two routing overrides (Phase 9C, D-233).
    /// Both sentences read the same preview resolvers the ρ summary uses, so they
    /// cannot describe a routing the run will not use.
    /// </summary>
    private void RecomputeRoutingWarnings()
    {
        RecomputeOneRouting(
            Binding?.FittedExitProbability,
            SimulationCoordinator.DefaultExitProbability,
            _pExitProvenance,
            PExit.Value,
            "p_exit",
            text => PExitFitText = text,
            warning => PExitOverrideWarning = warning);

        RecomputeOneRouting(
            Binding?.FittedBypassProbability,
            0.0,
            _pBypassProvenance,
            PBypass.Value,
            "p_bypass",
            text => PBypassFitText = text,
            warning => PBypassOverrideWarning = warning);
    }

    /// <summary>Builds one field's effective-value sentence and deviation sentence.</summary>
    private void RecomputeOneRouting(
        double? fitted,
        double fallback,
        FieldProvenance provenance,
        string? field,
        string name,
        Action<string> setText,
        Action<string?> setWarning)
    {
        double? typed = ParseUnitInterval(field);
        bool isOverride = ParametersSupplied && provenance == FieldProvenance.UserSet && typed is not null;

        setText(fitted is null
            ? $"No {name} data in this file, so the default {fallback:F3} is used."
            : isOverride
                ? $"Using your value {typed!.Value:F3}; the data implies {fitted.Value:F3}."
                : $"From the uploaded data: {fitted.Value:F3}.");

        setWarning(isOverride && fitted is { } dataValue
            && System.Math.Abs(dataValue - typed!.Value) > 1e-9
                ? $"⚠ Your {name} ({field}) deviates from the uploaded data's fit ({dataValue:F3}). " +
                  "The run will use your value."
                : null);
    }

    /// <summary>Parses a probability in [0, 1) — the engine's invariant (D-179).</summary>
    /// <param name="text">The field's raw text.</param>
    private static double? ParseUnitInterval(string? text) =>
        double.TryParse(text, out var value) && value >= 0 && value < 1 ? value : null;

    /// <summary>
    /// Fills the routing fields from the fit, but only while the Parameters channel
    /// is live; otherwise the displayed number would not be the one the run uses
    /// (Phase 9C, D-233). A user-set value is never replaced.
    /// </summary>
    private void ApplyFittedRouting()
    {
        if (!ParametersSupplied)
        {
            return;
        }

        _isRoutingAutoFill = true;
        try
        {
            if (_pExitProvenance != FieldProvenance.UserSet && Binding?.FittedExitProbability is { } exit)
            {
                PExit.Value = exit.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                _pExitProvenance = FieldProvenance.AutoFitted;
            }

            if (_pBypassProvenance != FieldProvenance.UserSet && Binding?.FittedBypassProbability is { } bypass)
            {
                PBypass.Value = bypass.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                _pBypassProvenance = FieldProvenance.AutoFitted;
            }
        }
        finally
        {
            _isRoutingAutoFill = false;
        }

        RecomputeRoutingWarnings();
    }

    /// <summary>
    /// Applies one load's fitted families and spreads to the fields the run reads
    /// (Phase 9C, D-231/D-232). μ is deliberately absent: 9P's resolver owns it,
    /// and <see cref="StageRow.ApplyFittedShape"/> carries only shape. A user-set
    /// family is never overwritten; it keeps its value and gets its deviation
    /// warning from the panel. Re-entrant calls are ignored, writes that do not
    /// change a value notify nobody, and the derived labels are raised once.
    /// </summary>
    /// <param name="report">Fits computed off the UI thread for the current file.</param>
    public void ApplyAutoFit(AutoFitReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (_isApplyingAutoFit)
        {
            return;
        }

        _isApplyingAutoFit = true;
        try
        {
            ApplyFittedArrival(report.InterArrival);

            foreach (var stage in report.Stages)
            {
                var row = StageRows.FirstOrDefault(r =>
                    string.Equals(r.StageName, stage.StageName, StringComparison.OrdinalIgnoreCase));
                if (row is null)
                {
                    // A stage the file reports but the panel does not configure is
                    // a stage-list mismatch (D-236), not a reason to invent a row.
                    Log.Warning("Auto-fit: no configured row for data stage '{Stage}'.", stage.StageName);
                    continue;
                }

                var best = stage.Fit.Best;

                // Keep THIS file's winner even when the row is a user override:
                // the deviation warning beside the field has to name it (D-232).
                row.BestFitSpec = best?.Spec;
                row.BestFitFamily = best?.Family;
                row.BestFitAic = best?.Aic ?? 0;
                row.FittedMuPerMinute = FittedRateFor(row.StageName);

                row.AutoFitBadge = null;
                if (row.FamilyProvenance == FieldProvenance.UserSet)
                {
                    row.FitDisclosure = best is null ? FitRefusalReason(stage.Fit)
                        : $"Data fit: {best.Family} (χ² p = {best.ChiSquare?.PValue:F3}).";
                    continue;
                }

                if (best is null)
                {
                    row.FitDisclosure =
                        $"⚠ Could not choose a family from this stage's data: {FitRefusalReason(stage.Fit)} " +
                        $"Using {row.ServiceFamily} (the current selection); the run will not follow the data's shape.";
                    continue;
                }

                // Equal values are skipped by the generated setters, so loading the
                // same file twice emits no second round of change notifications.
                row.ApplyFittedShape(best.Spec);
                row.RefreshShortcut(fitted: true);
                row.FamilyProvenance = FieldProvenance.AutoFitted;
                row.BestFitFamily = best.Family;
                row.BestFitAic = best.Aic;
                row.FitDisclosure =
                    $"Auto-fitted from the uploaded data: {best.Family} " +
                    $"(χ² p = {best.ChiSquare?.PValue:F3}). Change the family to override.";
                row.AutoFitBadge =
                    $"Best fit: {best.Family} (χ² p={best.ChiSquare?.PValue:F3})";
            }

            // 9A D-229: the derived first letter and inflow follow the family that
            // was just written; one call after the whole apply, not one per row.
            RefreshStageSourceLabels();
            RecomputeOverrideWarnings();
        }
        finally
        {
            _isApplyingAutoFit = false;
        }
    }

    /// <summary>
    /// Writes the inter-arrival winner into the Model section's family field and
    /// the one spread field that family uses. Mirrors
    /// <see cref="StageRow.ApplyFittedShape"/> without re-implementing it: arrivals
    /// are engine-wide, so there is no row to hang the shape on (D-231).
    /// </summary>
    /// <param name="fit">Fit of the inter-arrival series.</param>
    private void ApplyFittedArrival(GeneralFitResult fit)
    {
        var best = fit.Best;

        // The winner is stored before the provenance check: a user-set family on a
        // SECOND load must warn about the new file's winner, not the old one (D-232).
        _arrivalBestFitSpec = best?.Spec;
        _arrivalDataFitCaption = best is null ? null : new DataFitCaption(best.Family.ToString(), best.Aic);
        OnPropertyChanged(nameof(HasArrivalDataFit));

        if (_arrivalFamilyProvenance == FieldProvenance.UserSet)
        {
            ArrivalFitDisclosure = best is null ? FitRefusalReason(fit)
                : $"Data fit: {best.Family} (χ² p = {best.ChiSquare?.PValue:F3}).";
            return;
        }

        if (best is null)
        {
            ArrivalFitDisclosure =
                $"⚠ Could not choose a family from the inter-arrival data: {FitRefusalReason(fit)} " +
                $"Using {ArrivalFamily} (the current selection); the run will not follow the data's shape.";
            return;
        }

        string label = best.Family.ToString();
        if (InterArrivalDistribution != label)
        {
            InterArrivalDistribution = label;
        }

        ArrivalSpread.Value = FittedSpreadText(best.Spec) ?? string.Empty;
        _arrivalFamilyProvenance = FieldProvenance.AutoFitted;
        ArrivalFitDisclosure =
            $"Auto-fitted from the uploaded data: {best.Family} " +
            $"(χ² p = {best.ChiSquare?.PValue:F3}). Change the family to override.";
    }

    /// <summary>
    /// Recomputes every "this deviates from the uploaded data" sentence from the
    /// winner already stored on load and the field's current value (Phase 9C,
    /// §4.3, D-232). One home for the wording: call it after a load, after any
    /// family edit, and after a μ edit. No sentence means no deviation.
    /// </summary>
    private void RecomputeOverrideWarnings()
    {
        ArrivalOverrideWarning = null;
        if (_arrivalFamilyProvenance == FieldProvenance.UserSet
            && _arrivalBestFitSpec is { } arrivalWinner
            && ArrivalFamily != arrivalWinner.Family)
        {
            ArrivalOverrideWarning =
                $"⚠ This selection ({ArrivalFamily}) deviates from the uploaded data's best fit " +
                $"({arrivalWinner.Family}). The run will use {ArrivalFamily}; choose “Use the data fit” to follow the data.";
        }

        foreach (var row in StageRows)
        {
            row.FitOverrideWarning =
                row.FamilyProvenance == FieldProvenance.UserSet
                && row.BestFitFamily is { } winner
                && row.ServiceFamily != winner
                    ? $"⚠ This service family ({row.ServiceFamily}) deviates from the uploaded data's best fit ({winner}). " +
                      "The run will use this family; choose “Use the data fit” to follow the data."
                    : null;

            row.MuOverrideWarning =
                row.MuProvenance == MuProvenance.UserSet
                && row.FittedMuPerMinute is > 0
                && ParsePositive(row.MuValue) is { } typed
                && System.Math.Abs(typed - row.FittedMuPerMinute.Value) > 1e-9
                    ? $"⚠ This μ ({row.MuValue}) deviates from the uploaded data's fit " +
                      $"({row.FittedMuPerMinute.Value:G4}/min). The run will use this value; “Use the data fit” clears it."
                    : null;
        }
    }

    /// <summary>Parses a typed μ as a positive value, or null when blank/invalid.</summary>
    /// <param name="text">The field's raw text.</param>
    private static double? ParsePositive(string? text) =>
        double.TryParse(text, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : null;

    /// <summary>
    /// Restores the arrival family and spread the data chose, and retires its
    /// deviation warning (Phase 9C, D-232). The winner is already stored, so no
    /// fit is recomputed here.
    /// </summary>
    [RelayCommand]
    private void UseDataFitArrival()
    {
        if (_arrivalBestFitSpec is not { } spec)
        {
            return;
        }

        InterArrivalDistribution = spec.Family.ToString();
        ArrivalSpread.Value = FittedSpreadText(spec) ?? string.Empty;
        _arrivalFamilyProvenance = FieldProvenance.AutoFitted;
        ArrivalOverrideWarning = null;
        RefreshStageSourceLabels();
        RecomputeBlockingState();
    }

    /// <summary>The fitted spread in the shape the arrival spread field expects, or null when the family has none.</summary>
    /// <param name="spec">Winning fit from which only the spread is read.</param>
    private string? FittedSpreadText(DistributionSpec spec)
    {
        var fitting = TimeUnits.ToFitting(TimeUnit);
        return spec.Family switch
        {
            DistributionFamily.Gamma => spec.Shape?.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            DistributionFamily.Normal or DistributionFamily.Lognormal => spec.StdDev is { } sd
                ? FittingTimeUnits.FromMinutes(sd, fitting).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                : null,
            DistributionFamily.Uniform => spec.Min is { } lo && spec.Max is { } hi
                ? FittingTimeUnits.FromMinutes((hi - lo) / 2.0, fitting)
                    .ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                : null,
            _ => null,
        };
    }

    /// <summary>Uses the fitter's own first rejection reason, never a second hard-coded threshold.</summary>
    /// <param name="fit">A fit whose best candidate was rejected or absent.</param>
    private static string FitRefusalReason(GeneralFitResult fit) =>
        fit.AllCandidates.Any(c => !c.Rejected && c.ChiSquare is not null)
            ? "no candidate passed the chi-square goodness-of-fit test."
            : fit.AllCandidates.Select(c => c.RejectionReason)
                .FirstOrDefault(r => !string.IsNullOrEmpty(r))
                ?? "no candidate could be tested.";

    /// <summary>
    /// Answers a stage row's G/G/c request: fit a family to the loaded data for that
    /// stage, apply the winner, and say so — or refuse with a reason and put the
    /// notation back (Phase 8K, D-151).
    /// </summary>
    /// <remarks>
    /// The three refusals are the contract, not incidental branches. A G/G/c row
    /// names no family, so a refusal that left the notation in place would hand the
    /// run a stage whose family nobody chose. Every refusal therefore reverts the
    /// dropdown and leaves a cause-and-remedy message in the row's single inline
    /// error channel, and the threshold for "enough data" is deliberately not
    /// restated here: it lives in <see cref="GeneralDistributionFitter"/> and is
    /// reported through the fitter's own rejection reason, so there is one number.
    /// </remarks>
    /// <param name="row">The row that asked. Reverts its notation on every refusal.</param>
    private void HandleAutoFitRequested(StageRow row)
    {
        if (Binding is not { IsUsable: true })
        {
            row.SetInlineError(
                "G/G/c needs observed service times to choose a family, and no usable " +
                "data file is loaded. Load one on the Input tab, or pick a specific " +
                "family (M/M, M/D, D/M).");
            row.RevertSelectedModel();
            return;
        }

        var samples = StageServiceSamples(row);
        var fit = GeneralDistributionFitter.FitBest(
            samples ?? Array.Empty<double>(),
            SignificanceLevelForRun);

        if (fit.Best is null)
        {
            // FitBest states its own reason per candidate — "insufficient samples",
            // a degenerate variance, and so on — so the user is told which one bit
            // rather than a generic failure.
            var reason = FitRefusalReason(fit);
            row.SetInlineError($"G/G/c could not fit stage '{row.StageName}': {reason}");
            row.RevertSelectedModel();
            return;
        }

        // Phase 9P (D-245): the mode decides whether the blank μ is filled with a
        // rate or a duration. A fitted spec's Mean is a duration, so mean-wise
        // receives it directly instead of receiving its reciprocal in a
        // duration-shaped field.
        row.ApplyFittedSpec(fit.Best.Spec, ParameterMode);
        row.Servers.Value = ModelNotationParser.Parse(row.SelectedModel).ServerCount.ToString();
        row.RefreshShortcut(fitted: true);
        row.AutoFitBadge =
            $"Best fit: {fit.Best.Family} (χ² " +
            $"p={fit.Best.ChiSquare?.PValue:F3})";

        // A filled μ changes what this row's service rate is, and the auto-fit flag
        // changes how the source label reads, so both are re-derived before the UI
        // is next asked for them.
        RefreshStageSourceLabels();
    }

    /// <summary>
    /// The observed service times for a stage, taken from the loaded file's
    /// per-stage service column, matched by stage name. Null when no file is
    /// loaded or the file does not cover that stage.
    /// </summary>
    /// <remarks>
    /// Same lookup as <c>SimulationCoordinator</c> reads the fitted rates from, so
    /// the stage that is auto-fitted and the stage whose rate the coordinator
    /// resolves are guaranteed to be the same stage.
    /// </remarks>
    /// <param name="row">The stage whose samples are wanted.</param>
    private IReadOnlyList<double>? StageServiceSamples(StageRow row) =>
        Binding?.ServiceMinutesByStage.TryGetValue(row.StageName, out var times) == true
            ? times
            : null;

    /// <summary>
    /// Re-derives each stage row's read-only service-rate label and its μ-field
    /// visibility after any change that could affect them: the Parameters comma
    /// list, the loaded data, a mode switch or a stage-list resize (5d.1, D-112,
    /// 7C.5).
    /// </summary>
    private void RefreshStageSourceLabels()
    {
        for (int i = 0; i < StageRows.Count; i++)
        {
            var row = StageRows[i];
            row.ServiceRateLabel = BuildServiceRateLabel(row, i);
            // Phase 9P (D-242): the field is always available now, in both modes. In
            // fit mode its placeholder states the fitted value, so leaving it blank
            // visibly means "use the data" and typing in it means "override" — which
            // is what makes an override possible at all.
            row.IsMuVisible = true;
            row.MuPlaceholder = BuildMuPlaceholder(row);
            // Pushed per row rather than bound from the panel, because the extracted
            // StageRowControl cannot resolve a typed $parent[ItemsControl] binding.
            row.IsRateSourceVisible = IsCommaListMuVisible;

            // 9A D-229: the row's first Kendall letter and its recorded arrival
            // family are both derived from the Model section's engine-wide choice.
            // Assign only on an actual change: RefreshStageSourceLabels runs after
            // every μ edit and auto-fit, and re-pushing an unchanged family would
            // rebase (and silently rewrite) a valid G/G/c notation each time.
            if (row.ArrivalFamily != ArrivalFamily)
            {
                row.ArrivalFamily = ArrivalFamily;
            }

            // 9A G6d/e: the row cannot see the panel's unit, so its field captions
            // are pushed from here — the same pattern the two flags above use.
            var muCaption = FieldCaption(
                "Service rate μ", "Service mean 1/μ", TimeUnit, IsMeanWise);
            row.MuLabel = muCaption.Label;
            row.MuUnit = muCaption.Unit;

            var fitting = TimeUnits.ToFitting(TimeUnit);
            var spreadName = row.NeedsStdDev
                ? "Standard deviation σ"
                : row.NeedsSpread ? "Half-width w" : "Spread";
            row.SpreadLabel = $"{spreadName} ({FittingTimeUnits.Label(fitting)})";
            row.SpreadUnit = FittingTimeUnits.RateUnit(fitting);
        }
    }

    /// <summary>
    /// The μ field's placeholder: the example in manual mode, and the fitted value
    /// in fit mode so the number the run would use is visible without being typed
    /// (Phase 9P, D-242).
    /// </summary>
    /// <remarks>
    /// Printed in the shape the current <see cref="ParameterMode"/> shows (a rate
    /// rate-wise, a duration mean-wise) and in the configuration's unit. With the
    /// default minutes the bare number is right because the field's caption already
    /// carries the minute unit; any other unit carries its own suffix, because a
    /// bare number under the wrong caption would be read as per-minute.
    /// </remarks>
    /// <param name="row">The row whose placeholder is wanted.</param>
    /// <returns>Placeholder text for the μ field.</returns>
    private string BuildMuPlaceholder(StageRow row)
    {
        const string Example = "e.g., 0.8";
        double? fitted = FittedRateFor(row.StageName);
        if (SourceMode != DataSourceMode.FitFromData || fitted is not > 0)
        {
            return Example;
        }

        double value = IsMeanWise
            ? ToMinutes(1.0 / fitted.Value, TimeUnit)
            : FittingTimeUnits.RateFromPerMinute(fitted.Value, TimeUnits.ToFitting(TimeUnit));

        if (TimeUnit == TimeUnit.Minutes)
        {
            return $"{value:0.###}";
        }

        return IsMeanWise
            ? $"{value:0.###} {TimeUnits.Label(TimeUnit)} (mean)"
            : $"{value:0.###}/{TimeUnits.RateUnit(TimeUnit)}";
    }

    /// <summary>
    /// Restates every fitted-rate label after the time unit changes
    /// (Phase 8W; one axis since Phase 9P/D-240).
    /// </summary>
    /// <remarks>
    /// The labels are the Parameters section's view of the same fit, so they cannot
    /// be left quoting the previous unit. The shell calls this when the Input tab's
    /// derived fitting unit has been refreshed.
    /// </remarks>
    public void RefreshFittedUnitLabels() => RefreshStageSourceLabels();

    /// <summary>
    /// "μ = 0.25 (from data)" for a fitted stage, "μ = 0.80 (manual)" for a
    /// comma-list entry, "μ = 0.60 (per-stage)" for a row-field value, or
    /// "μ = — (no source)". Built from <see cref="ResolveMu"/>, so the label and
    /// the run cannot disagree about which source won (Phase 9P, D-242).
    /// </summary>
    /// <remarks>
    /// Phase 8K read <c>IsMuFittedLocally</c> first and never cleared it, so a μ the
    /// user overrode would still read "(fitted)" while the run used the typed value
    /// (seam S3). Reading provenance instead means the label describes the number
    /// that will actually run.
    /// </remarks>
    private string BuildServiceRateLabel(StageRow row, int index)
    {
        var (perMinute, source) = ResolveMu(row, index);
        if (perMinute is not > 0)
        {
            return "μ = — (no source)";
        }

        return source switch
        {
            MuProvenance.UserSet => $"μ = {DescribeMu(perMinute.Value)} (per-stage)",
            MuProvenance.Fitted => FittedRateFor(row.StageName) is > 0
                ? $"μ = {DescribeFittedRate(perMinute.Value)} (from data)"
                : $"μ = {DescribeMu(perMinute.Value)} (fitted)",
            // Default is either the comma list (nothing typed on the row) or a value
            // that was typed before any fit existed. No chain is re-walked here: a
            // blank row field cannot have supplied the number.
            _ => string.IsNullOrWhiteSpace(row.MuValue)
                ? $"μ = {DescribeMu(perMinute.Value)} (manual)"
                : $"μ = {DescribeMu(perMinute.Value)} (per-stage)",
        };
    }

    /// <summary>
    /// Formats a per-minute μ in the configuration's shape and unit: a rate when
    /// rate-wise, a duration when mean-wise, in <see cref="TimeUnit"/> (Phase 9P).
    /// </summary>
    /// <param name="perMinute">The rate in events per minute.</param>
    /// <returns>The number as the user would type it, plus its unit when not minutes.</returns>
    private string DescribeMu(double perMinute)
    {
        double value = IsMeanWise
            ? ToMinutes(1.0 / perMinute, TimeUnit)
            : FittingTimeUnits.RateFromPerMinute(perMinute, TimeUnits.ToFitting(TimeUnit));

        if (TimeUnit == TimeUnit.Minutes)
        {
            return $"{value:0.##}";
        }

        return IsMeanWise
            ? $"{value:0.##} {TimeUnits.Label(TimeUnit)}"
            : $"{value:0.##}/{TimeUnits.RateUnit(TimeUnit)}";
    }

    /// <summary>
    /// Formats a fitted per-minute rate for a stage row, in the one unit the whole
    /// configuration uses (Phase 8W, redesigned by Phase 9P/D-240).
    /// </summary>
    /// <remarks>
    /// Minutes-in, minutes-out keeps the historic "μ = 0.25" form byte-identical.
    /// Any other unit prints the rate with its denominator — "μ = 20/hour" —
    /// because a fitted μ is a rate and a bare "20" would be read as per-minute.
    /// Before 9P this printed "<i>fit unit</i> = <i>manual unit</i>" when the two
    /// selectors disagreed; one axis makes that state unreachable, so the label
    /// states the single unit instead of two conversions of the same number.
    /// </remarks>
    /// <param name="perMinute">The fitted rate in events per minute.</param>
    /// <returns>The rate text without the surrounding "μ = … (from data)".</returns>
    private string DescribeFittedRate(double perMinute)
    {
        if (TimeUnit == TimeUnit.Minutes)
        {
            return $"{perMinute:0.##}";
        }

        double perUnit = FittingTimeUnits.RateFromPerMinute(perMinute, TimeUnits.ToFitting(TimeUnit));
        return $"{perUnit:0.##}/{TimeUnits.RateUnit(TimeUnit)}";
    }

    /// <summary>
    /// The manual comma-list μ per stage in index order (null for entries that
    /// are blank or unparsable). Empty in manual mode — the list is hidden and
    /// the per-stage fields are authoritative (7C.5) — and while Parameters is
    /// OFF, because OFF means "not supplied" (D-103).
    /// </summary>
    private IReadOnlyList<double?> ManualMuParts()
    {
        if (SourceMode != DataSourceMode.FitFromData
            || !ParametersIsOptionalEnabled
            || string.IsNullOrWhiteSpace(ManualMuPerStage.Value))
        {
            return Array.Empty<double?>();
        }

        return ManualMuPerStage.Value.Split(',')
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .Select(part => double.TryParse(part, out var rate) && rate > 0 ? rate : (double?)null)
            .ToArray();
    }

    /// <summary>The data-fitted service rate for a stage name, or null.</summary>
    private double? FittedRateFor(string stageName)
    {
        var binding = Binding;
        if (binding is null)
        {
            return null;
        }

        int index = -1;
        for (int i = 0; i < binding.StageNames.Count; i++)
        {
            if (string.Equals(binding.StageNames[i], stageName, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || index >= binding.FittedServiceRates.Count)
        {
            return null;
        }

        double rate = binding.FittedServiceRates[index];
        return double.IsFinite(rate) && rate > 0 ? rate : null;
    }

    /// <summary>
    /// The one μ resolver (Phase 9P, D-242): every caller that needs a stage's
    /// effective service rate goes through this method, and nothing else walks the
    /// chain.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Precedence in fit mode is <c>UserSet → fitted → comma list → typed fallback</c>.
    /// The owner ruled on 2026-11-15 that the fit wins by default and that an
    /// explicit edit must still reach the run so the simulator can be tested with a
    /// modified μ. A value typed before any file was loaded is *not* an override —
    /// there was no fit for it to override — so it stays
    /// <see cref="MuProvenance.Default"/> and the fit takes over when the file
    /// arrives.
    /// </para>
    /// <para>
    /// Typed values are converted with <see cref="ToPerMinute"/> <b>inside</b> this
    /// method, so the ρ preview, the label and the run cannot disagree about the
    /// unit. The fitted rate is already per-minute and is not converted: it comes
    /// from the file, not from a typed field.
    /// </para>
    /// </remarks>
    /// <param name="row">The stage row.</param>
    /// <param name="index">The row's index in <see cref="StageRows"/>.</param>
    /// <returns>The rate in per-minute units and where it came from; null when no source is usable.</returns>
    private (double? PerMinute, MuProvenance Source) ResolveMu(StageRow row, int index)
    {
        // Manual mode: the row's own field is the only source (§19.4). The comma
        // list is hidden there, so it is never consulted.
        if (SourceMode == DataSourceMode.EnterManually)
        {
            return (ParseTypedMu(row), MuProvenance.Default);
        }

        if (row.MuProvenance == MuProvenance.UserSet && ParseTypedMu(row) is { } userSet)
        {
            return (userSet, MuProvenance.UserSet);
        }

        if (FittedRateFor(row.StageName) is > 0 and var fitted)
        {
            return (fitted, MuProvenance.Fitted);
        }

        var manualParts = ManualMuParts();
        if (index >= 0 && index < manualParts.Count && manualParts[index] is { } manual)
        {
            // The comma list is a typed source, so it is converted here too. Before
            // 9P it ignored the time unit entirely, which made it the one μ entry
            // whose number meant something different from its neighbours.
            return (ToPerMinute(IsMeanWise ? 1.0 / manual : manual, TimeUnit), MuProvenance.Default);
        }

        double? typed = ParseTypedMu(row);
        return (typed, row.MuProvenance == MuProvenance.Fitted && typed is not null
            ? MuProvenance.Fitted
            : MuProvenance.Default);
    }

    /// <summary>
    /// Parses a row's typed μ into per-minute units, applying the parameter mode and
    /// the time unit. Null when the text is blank, non-positive or not finite.
    /// </summary>
    /// <param name="row">The stage row.</param>
    /// <returns>The rate per minute, or null.</returns>
    private double? ParseTypedMu(StageRow row)
    {
        if (!double.TryParse(row.MuValue, out var value) || !(value > 0) || !double.IsFinite(value))
        {
            return null;
        }

        return ToPerMinute(IsMeanWise ? 1.0 / value : value, TimeUnit);
    }

    /// <summary>
    /// The effective μ in per-minute units for display/gating. Thin wrapper over
    /// <see cref="ResolveMu"/>; the resolver is the only place the chain is walked.
    /// </summary>
    private double? EffectiveMu(StageRow row, int index) => ResolveMu(row, index).PerMinute;

    /// <summary>
    /// Re-derives <see cref="StartIsEnabled"/> from every field's error state
    /// AND the current mode's completeness rules (D-128, 7C.6). The Start button
    /// stays enabled only while the configuration is runnable: in FitFromData
    /// mode that means a usable file and a resolvable μ for every stage; in
    /// EnterManually mode a valid λ, every per-stage μ, a server count and a
    /// valid p_exit. Fields of an optional section that is switched OFF do
    /// **not** participate — OFF means "not supplied" (D-103). The same rule
    /// applies to fields hidden by the current run mode (D-105, 4-c.1).
    /// <see cref="StartBlockedMessage"/> names exactly what is missing.
    /// </summary>
    private void RecomputeBlockingState()
    {
        // Phase 9P (D-244): the gate reads the fields that are VISIBLE AND IN USE,
        // never a hand-written chain of `HasError` checks. A hidden field (p_exit
        // with one stage, the comma list in manual mode, the cap in a diagnostic
        // trace) is simply not in this collection, so a stale error on it cannot
        // disable Start — the two 9A G4 repros.
        //
        // The arrival spread is evaluated from the current text rather than from
        // HasError: the error flag is only raised on blur (FR-UI-17), and Start
        // must not depend on whether the user happened to leave the field.
        bool arrivalSpreadInvalid = !IsArrivalSpreadValid();

        var erroredFields = GatedFields()
            .Where(entry => entry.Field.HasError)
            .ToList();
        var sectionsWithErrors = erroredFields
            .Select(entry => entry.Section)
            .Distinct()
            .ToList();

        var missing = new List<string>();
        if (arrivalSpreadInvalid)
        {
            missing.Add(
                $"the arrival spread ({ArrivalSpreadLabel.ToLowerInvariant()}) is missing, " +
                "zero, or too large for the mean inter-arrival time. For constant arrivals select Deterministic.");
        }
        else if (sectionsWithErrors.Count == 0)
        {
            // No field-level error: ask the mode's completeness rules, which name
            // the missing VALUE (λ, μ, a file) rather than the field holding it.
            CollectServerGaps(missing);
            if (SourceMode == DataSourceMode.EnterManually)
            {
                CollectManualModeGaps(missing);
            }
            else
            {
                CollectFitModeGaps(missing);
            }
        }

        if (PriorityEnabled && (ImportPriorityWeights
            ? Binding?.IsUsable != true || Binding.DataSet?.Columns.Any(c => c.Equals("priority", StringComparison.OrdinalIgnoreCase)) != true
            : ParsePriorityWeights() is null))
            missing.Add("valid priority probabilities (1–10 comma-separated nonnegative weights), or a CSV priority column");

        if (!TryStageCount(out var validStageCount) || validStageCount is < 1 or > 3)
            missing.Add("the number of stages must be between 1 and 3");

        if (IsAutoFitting)
        {
            missing.Add("fitting the uploaded data (this finishes on its own)");
        }

        if (missing.Count == 0 && sectionsWithErrors.Count == 0 && _capacityWarning.Length > 0)
        {
            missing.Add($"Utilisation reaches or exceeds 100% at {_capacityWarning}. Check input data, arrival rates, service rates and server counts. Keep ρ below 1");
        }

        bool blocked = missing.Count > 0 || sectionsWithErrors.Count > 0;

        // A disabled Start must always say why (D-244). Field-level errors are
        // named by their inline messages, which can leave the banner empty, so a
        // fallback names the section AND the field that still needs attention —
        // "Parameters … (p_bypass)" is something the user can go and fix, where a
        // bare section name leaves them hunting for the red border.
        if (blocked && missing.Count == 0)
        {
            string fields = string.Join(
                ", ", erroredFields.Select(entry => entry.FieldName).Distinct());
            missing.Add(
                $"{string.Join(" and ", sectionsWithErrors)} still has a field marked in red " +
                $"({fields}) — fix it to enable Start");
        }

        StartIsEnabled = !blocked;
        StartBlockedMessage = missing.Count == 0
            ? ""
            : "Cannot start: " + string.Join(", ", missing) + ".";
        StartCalculationCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// The fields the Start gate may consult, paired with the section that owns
    /// each one and the name the user knows it by (Phase 9P, D-244).
    /// </summary>
    /// <remarks>
    /// "In use" is decided by exactly the visibility rules the panel binds, so a
    /// field the user cannot see is a field that cannot block. That is the whole
    /// point: before 9P the gate checked hidden controls, and a stale error on a
    /// control scrolled out of sight disabled Start with no way to find it.
    /// Collapsed sections are still in use — collapsing is a view choice, not a
    /// configuration one.
    /// </remarks>
    /// <returns>Every visible, in-use field, with its section and field name.</returns>
    private IEnumerable<(string Section, string FieldName, ConfigFieldViewModel Field)> GatedFields()
    {
        yield return (ModelSection, "significance level", SignificanceLevel);
        if (ArrivalSpreadVisible)
        {
            yield return (ModelSection, "arrival spread", ArrivalSpread);
        }

        yield return (StagesSection, "stage count", StageCount);
        foreach (var row in StageRows)
        {
            yield return (StagesSection, $"{row.StageName} server count", row.Servers);
        }

        if (ParametersSupplied)
        {
            yield return (ParametersSection, "λ", ManualLambda);
            if (IsCommaListMuVisible)
            {
                yield return (ParametersSection, "μ per stage", ManualMuPerStage);
            }

            if (PExitVisible)
            {
                yield return (ParametersSection, "p_exit", PExit);
            }

            if (PBypassVisible)
            {
                yield return (ParametersSection, "p_bypass", PBypass);
            }
        }

        if (IsMultiDay)
        {
            yield return (HorizonSection, "operating days", Days);
        }

        if (DailyCapVisible)
        {
            yield return (HorizonSection, "daily cap", DailyCap);
        }

        if (IsDiagnosticTrace && IsCustomMinutesVisible)
        {
            yield return (HorizonSection, "custom minutes", CustomMinutes);
        }

        if (AdvancedIsOptionalEnabled)
        {
            yield return (AdvancedSection, "random seed", Seed);
        }
    }

    /// <summary>Adds a message for every stage whose server count is not an integer ≥ 1 (defence in depth on top of the blur error).</summary>
    private void CollectServerGaps(List<string> missing)
    {
        foreach (var row in StageRows)
        {
            if (!int.TryParse(row.Servers.Value, out var servers) || servers < 1)
            {
                missing.Add($"{row.StageName} needs at least one server");
            }
        }
    }

    /// <summary>
    /// Completeness gaps for EnterManually mode (7C.6): λ, every per-stage μ and
    /// p_exit (for 2+ stages). Each gap is named with the offending field.
    /// </summary>
    private void CollectManualModeGaps(List<string> missing)
    {
        if (string.IsNullOrWhiteSpace(ManualLambda.Value))
        {
            missing.Add("λ (arrival rate) is missing");
        }
        else if (!(double.TryParse(ManualLambda.Value, out var lambda) && lambda > 0))
        {
            missing.Add("λ (arrival rate) must be a positive number");
        }

        foreach (var row in StageRows)
        {
            if (string.IsNullOrWhiteSpace(row.MuValue))
            {
                missing.Add($"{row.StageName} has no μ");
            }
            else if (!(double.TryParse(row.MuValue, out var mu) && mu > 0))
            {
                missing.Add($"{row.StageName} has an invalid μ");
            }
        }

        if (PExitVisible)
        {
            if (string.IsNullOrWhiteSpace(PExit.Value))
            {
                missing.Add("p_exit is missing");
            }
            else if (!(double.TryParse(PExit.Value, out var pExit) && pExit >= 0 && pExit < 1))
            {
                missing.Add("p_exit must be less than 1");
            }
        }
    }

    /// <summary>
    /// Completeness gaps for FitFromData mode (7C.6): a usable file and a
    /// resolvable μ for every configured stage (fitted or overridden).
    /// </summary>
    private void CollectFitModeGaps(List<string> missing)
    {
        if (Binding is not { IsUsable: true })
        {
            missing.Add("upload a usable data file");
            return;
        }

        for (int i = 0; i < StageRows.Count; i++)
        {
            if (EffectiveMu(StageRows[i], i) is not { } mu || mu <= 0)
            {
                missing.Add($"{StageRows[i].StageName} has no μ");
            }
        }
    }

    /// <summary>
    /// Snaps the current validated fields into a <see cref="SimulationParameters"/>
    /// the coordinator can run. Manual values are mode-converted (rate vs
    /// mean-wise); a blank manual value becomes null so the coordinator falls
    /// back to the fitted values (D-104).
    /// </summary>
    /// <returns>The parameters, or null when a required field cannot be parsed (defence in depth — Start is already gated).</returns>
    public SimulationParameters? TryBuildRunParameters()
    {
        if (PriorityEnabled && !ImportPriorityWeights && ParsePriorityWeights() is null)
            return null;
        if (PriorityEnabled && ImportPriorityWeights &&
            (Binding?.IsUsable != true || !Binding.DataSet!.Columns.Any(column => column.Equals("priority", StringComparison.OrdinalIgnoreCase))))
            return null;

        if (!TryStageCount(out var stageCount) || stageCount is < 1 or > 3)
        {
            return null;
        }

        // The diagnostic duration dropdown owns the arrival window (D-174 ruling 6);
        // the free-text field backs only its Custom option. The calendar run modes
        // do not read it AT ALL — they take their length from GeneratorDays — so
        // a malformed hidden field must not refuse a run that never looks at it.
        // Resolving it unconditionally would have done exactly that: a user who
        // typed a bad custom value, switched to "Multi-day", and forgot the field
        // was still there would find Start silently refusing, with the offending
        // control scrolled out of sight.
        int horizonMinutes = IsDiagnosticTrace ? ResolveDiagnosticMinutes() : DefaultDiagnosticMinutes;
        if (horizonMinutes < 1)
        {
            return null;
        }

        var mode = ParameterMode;
        // Rate-wise values convert straight to per-minute; mean-wise values are
        // inverted (rate = 1 / mean) BEFORE the unit conversion. Both paths
        // then land in the engine's native minutes (D-125).
        double? Convert(double? value) => value is { } v
            ? ToPerMinute(mode == ParameterMode.MeanWise ? 1.0 / v : v, TimeUnit)
            : null;
        double? ParsePositive(ConfigFieldViewModel field) =>
            !ParametersSupplied || string.IsNullOrWhiteSpace(field.Value) || !double.TryParse(field.Value, out var v) || !(v > 0)
                ? null
                : v;

        // Phase 9P (D-242): the comma list is no longer resolved here. It is one
        // source inside ResolveMu, which converts it with the same unit and mode as
        // every other typed μ — before 9P it ignored the time unit, so it was the
        // one μ entry whose number meant something different from its neighbours.

        double? manualLambda = Convert(ParsePositive(ManualLambda));

        var names = new List<string>(stageCount);
        var serverCounts = new List<int>(stageCount);
        var manualRates = new List<double?>(stageCount);

        // Phase 8J: the per-stage service family and the μ it belongs to, built here
        // from the same `rate` value so the two can never disagree. `ServiceFamilies`
        // carries the family; `serviceRates` carries μ as entered (null = not entered,
        // so the coordinator fits it). The spec's Mean is filled from the same μ for
        // the same reason — it is never recovered by inverting a Mean, because that
        // round trip is not bit-reversible (D-146 caveat 1, D-147).
        var serviceFamilies = new List<DistributionSpec>(stageCount);
        var serviceRates = new List<double?>(stageCount);
        int rowIndex = 0;
        foreach (var row in StageRows)
        {
            names.Add(row.StageName);
            if (!int.TryParse(row.Servers.Value, out var servers) || servers < 1)
            {
                return null;
            }

            serverCounts.Add(servers);

            // Phase 9P (D-242): one resolver decides the stage's rate, and the
            // coordinator, the source label and the ρ preview all read that same
            // answer. `rate` is what the COORDINATOR resolves against, `specRate` is
            // what the spec is BUILT from.
            //
            // They differ in exactly one case: a Default-provenance stage the file
            // covers. There the manual slot is deliberately left null so the
            // coordinator's fitted fallback wins (7C.5), while the SPEC is built from
            // the fitted rate — its Mean is already known (D-159, B-011 case 1), and
            // building from null left Gamma's `Scale = mean/k` and Uniform's
            // `Min`/`Max = mean ∓ w` as NaN, so the sampler threw on a configuration
            // the Start gate had every reason to accept.
            //
            // A UserSet μ — one the user typed while a fit existed — is NOT left null:
            // the owner ruled on 2026-11-15 that an explicit edit must reach the run so
            // the simulator can be exercised with a modified μ.
            var (perMinute, muSource) = ResolveMu(row, rowIndex);
            double? rate;
            double? specRate;
            if (SourceMode == DataSourceMode.FitFromData
                && muSource != MuProvenance.UserSet
                && FittedRateFor(row.StageName) is > 0 and var fitted)
            {
                rate = null;
                specRate = fitted;
            }
            else
            {
                rate = specRate = perMinute;
            }

            manualRates.Add(rate);
            serviceRates.Add(rate);

            // Phase 8K (D-150): build the spec from the family and the SAME resolved μ
            // the coordinator will use, so Mean and ServiceRate cannot disagree.
            //
            // Cleared here, before the checks, so fixing the field clears the error on
            // the very next attempt (FR-UI-17) rather than needing a separate reset.
            row.InlineError = string.Empty;

            // B-011 case 2: no μ from any of the three sources, for a family that cannot
            // be built without one. Refuse HERE, naming the stage and the field, instead
            // of building a NaN-mean spec and letting the coordinator discover it — the
            // refusal that eventually surfaced ("requires Scale > 0", from inside Core)
            // named a spread field the user never touched.
            //
            // SCOPE, and it is deliberate: this fires for Gamma and Uniform ONLY. Those
            // two encode the mean a SECOND time — `Scale = mean/k` and
            // `Min`/`Max = mean ∓ w` — so an unknown mean leaves them NaN and the
            // sampler throws on a configuration the Start gate had every reason to
            // accept. Exponential, Deterministic, Normal and Lognormal need no mean at
            // build time: their spread is either absent or a mean-independent σ, and a
            // blank μ for them still means "fit me at run time" (D-104/7C.5) — the Path A
            // workflow §19.1 requires, where a user uploads a file and types no
            // parameters. Refusing every family here broke exactly that (9 tests), so
            // the check is scoped to the families where the failure was reachable.
            // "finite positive", not merely "> 0": double.TryParse happily accepts
            // "Infinity" and "1e400" (the latter overflows to +∞), so a μ that LOOKS
            // present would otherwise pass this test and build a spec with mean 0.
            // FittedRateFor already rejects non-finite rates (line 1388); this line is
            // what keeps the comma list and the row field to the same standard.
            // "finite positive", not merely "> 0": double.TryParse accepts "1e400" and
            // returns +infinity, so a mu that LOOKS present would otherwise pass this
            // test. In rate-wise mode nothing downstream catches it -- the spec is built
            // with mean 0, no error is raised, and the simulation quietly produces
            // meaningless output. That is worse than a refusal, so it is refused.
            // FittedRateFor already rejects non-finite rates; this line holds the
            // comma list and the row field to the same standard.
            // "finite positive", not merely "> 0": double.TryParse accepts "1e400" and
            // returns +infinity, so a mu that LOOKS present would otherwise pass this
            // test. In rate-wise mode nothing downstream catches it -- the spec is built
            // with mean 0, no error is raised, and the simulation quietly produces
            // meaningless output. That is worse than a refusal, so it is refused.
            // FittedRateFor already rejects non-finite rates; this line holds the
            // comma list and the row field to the same standard.
            bool muResolved = specRate is { } resolvedMu
                && double.IsFinite(resolvedMu)
                && resolvedMu > 0;
            if (!muResolved
                && row.ServiceFamily is DistributionFamily.Gamma or DistributionFamily.Uniform)
            {
                row.InlineError =
                    $"No service rate for {row.StageName}: enter μ on the row, in the " +
                    $"per-stage μ list, or load a data file that covers {row.StageName}. " +
                    $"A {row.ServiceFamily} stage needs a mean service time before its " +
                    "spread can be applied.";
                return null;
            }

            var spec = BuildSpec(row, specRate, TimeUnit);
            if (spec is null)
            {
                // BuildSpec has written the reason on the row. Refusing the run here is
                // what makes the message reachable: the alternative is the sampler
                // factory throwing an opaque "requires StdDev > 0" from inside Core.
                return null;
            }

            serviceFamilies.Add(spec);
            rowIndex++;
        }

        double? pExitOverride = ParametersSupplied && !string.IsNullOrWhiteSpace(PExit.Value)
            && double.TryParse(PExit.Value, out var pExit) && pExit >= 0 && pExit < 1
                ? pExit
                : null;

        // Same shape as p_exit. Blank means "not overridden", which lets the
        // coordinator fall back to the value fitted from the file.
        double? pBypassOverride = ParametersSupplied && !string.IsNullOrWhiteSpace(PBypass.Value)
            && double.TryParse(PBypass.Value, out var pBypass) && pBypass >= 0 && pBypass < 1
                ? pBypass
                : null;

        var runMode = ActiveRunMode;
        int generatorDays = runMode == RunMode.MultiDay && int.TryParse(Days.Value, out var days)
            ? days
            : runMode == RunMode.MultiDay ? 0 : 1;
        if (runMode == RunMode.MultiDay && generatorDays < 1)
        {
            return null;
        }

        int? dailyCap = int.TryParse(DailyCap.Value, out var cap) && cap >= 1 ? cap : null;

        _ = Enum.TryParse<DayOfWeek>(StartDay, ignoreCase: true, out var startDay);

        // Arrival process (Phase 8V, D-211). Arrivals are still one engine-wide
        // stream, never per stage (D-150 ruling 3): the Model section's dropdown is
        // the only authority. The dropdown names the family and ArrivalSpread
        // carries the shape; λ fixes the mean, so the spec is built with the λ this
        // view model can see and the coordinator relocates it onto the λ it finally
        // resolves (WithMean preserves Ca²). Exponential keeps a null spec so the
        // engine takes its legacy sampler and the D-054 regression cannot move.
        DistributionSpec? arrivalSpec = null;
        var arrivalFamily = ArrivalFamily;
        if (arrivalFamily != DistributionFamily.Exponential)
        {
            double? spread = arrivalFamily == DistributionFamily.Deterministic
                ? null
                : double.TryParse(ArrivalSpread.Value, out var parsedSpread) && parsedSpread > 0
                    ? parsedSpread
                    : null;

            if (arrivalFamily != DistributionFamily.Deterministic && spread is null)
            {
                return null;
            }

            try
            {
                arrivalSpec = DistributionSpecOperations.Create(
                    arrivalFamily,
                    mean: ResolveArrivalMean(),
                    spread: spread);
            }
            catch (ArgumentException)
            {
                // The Start gate already refuses an unusable spread; this is the
                // defence-in-depth path, and returning null keeps the failure at the
                // form instead of throwing from inside BuildParameters.
                return null;
            }
        }

        return new SimulationParameters(
            mode,
            InterArrivalDistribution ?? "Exponential",
            manualLambda,
            names,
            serverCounts,
            manualRates,
            runMode,
            horizonMinutes,
            generatorDays,
            startDay,
            dailyCap,
            EffectiveSeed,
            pExitOverride,
            EffectiveTraceLevel)
        {
            PriorityWeights = PriorityEnabled ? ParsePriorityWeights() ?? Array.Empty<double>() : Array.Empty<double>(),
            ImportPriorityWeights = PriorityEnabled && ImportPriorityWeights,
            StageDisciplines = StageRows.Select(row => PriorityEnabled ? row.Discipline : QueueDiscipline.Fifo).ToArray(),
            PBypassOverride = pBypassOverride,
            ArrivalDistribution = arrivalSpec,
            ServiceFamilies = serviceFamilies,
            ServiceRates = serviceRates,
            LambdaSource = SelectedLambdaSource(),
            WindowLambdaOverride = WindowLambdaAccessor?.Invoke(),
            // Read through the same delegate in the same object-initializer, so the
            // window and the λ divided by it come from one state (D-173).
            SelectedWindow = SelectedWindowAccessor?.Invoke(),
        };
    }

    /// <summary>
    /// Reads the user's MLE-vs-window λ choice (D-173, ruling 7).
    /// </summary>
    /// <remarks>
    /// A delegate, not a stored field, so <see cref="MainViewModel"/> stays the only
    /// place the value lives — the config panel reads the live value at build time
    /// and keeps no copy that could fall out of step with it. Unset (the unit
    /// tests construct this view model standalone) falls back to MLE, which is the
    /// default the record already carries.
    /// </remarks>
    /// <returns>The chosen estimator, or <see cref="LambdaSource.Mle"/> if unwired.</returns>
    private LambdaSource SelectedLambdaSource() => LambdaSourceAccessor?.Invoke() ?? LambdaSource.Mle;

    /// <summary>
    /// Reads the Input tab's window λ for the window the user selected, so the
    /// run uses the same figure the Input tab displays (D-172, D-173).
    /// </summary>
    /// <remarks>
    /// A delegate for the same reason as <see cref="LambdaSourceAccessor"/>: the
    /// Input tab owns the window selection and re-derives this number whenever
    /// the dropdown changes, so a stored copy here would be a second answer to a
    /// question that already has one. Unset (standalone unit tests, and the CLI)
    /// yields null, and the coordinator falls back to the binding's auto-detected
    /// window λ.
    /// </remarks>
    public Func<double?>? WindowLambdaAccessor { get; set; }

    /// <summary>
    /// Reads the window the selected-window λ was divided by (D-173).
    /// </summary>
    /// <remarks>
    /// A delegate for the same reason as <see cref="WindowLambdaAccessor"/>, and
    /// the reason it is a SEPARATE delegate rather than a stored copy is the
    /// receipt: the calculations dialog has to name the divisor of the λ that
    /// ran, and a window captured at a different moment from the λ could name a
    /// different one. Unset yields null and the receipt falls back to the
    /// file's own observed window.
    /// </remarks>
    public Func<ObservationWindow?>? SelectedWindowAccessor { get; set; }

    /// <summary>
    /// Builds the <see cref="DistributionSpec"/> for one stage from its row's family
    /// and the mode-converted μ that will also be handed to the engine as
    /// <c>StageSpec.ServiceRate</c> (Phase 8K, D-150).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The architecture is that <b>μ is the only location parameter</b>: the user types
    /// one mean service time and picks a family, and the family's own parameters control
    /// <i>spread only</i>. That is the fix for the disagreement that made an earlier
    /// draft impossible — a row where μ and the raw parameters were both entered could
    /// describe two different distributions at once.
    /// </para>
    /// <para>
    /// Consequently every family satisfies one invariant:
    /// <c>ServiceRate == 1 / Mean == μ</c>. The D-147 debug check in
    /// <c>StageSpec</c> tests exactly that, so it holds globally with no scoping and no
    /// Core change. The sampler's own mean agrees too: Gamma draws from
    /// <c>k · Scale = k · (Mean / k) = Mean</c>, and Uniform from
    /// <c>((Mean − w) + (Mean + w)) / 2 = Mean</c>.
    /// </para>
    /// <para>
    /// When μ is null the mean is genuinely unknown — the coordinator will fit it from
    /// data — so the spec is built with a NaN mean, exactly as Phase 8J did, and the
    /// spread fields are still carried through for the coordinator to use.
    /// </para>
    /// </remarks>
    /// <param name="row">The stage row, holding the family and the spread text.</param>
    /// <param name="rate">Mode-converted μ per minute, or null when not entered.</param>
    /// <param name="unit">
    /// The unit the row's spread field is typed in (Phase 9P, D-240). A spread is a
    /// duration, so σ and the uniform half-width convert by the same rule as μ while
    /// the Gamma shape k — unitless — does not convert at all.
    /// </param>
    /// <param name="reportErrors">
    /// When false the refusal is silent: the ρ preview calls this on every keystroke
    /// and must not paint a blur-time error into the row before the user has left
    /// the field (FR-UI-17). The run path keeps the default, so its refusals are
    /// still written where the user can read them.
    /// </param>
    /// <returns>
    /// The spec, or null when the family needs a spread parameter that is missing or
    /// invalid. Null is a refusal, not a default: the caller stops the run so the user
    /// gets the reason on the row instead of an exception from the sampler factory.
    /// </returns>
    internal static DistributionSpec? BuildSpec(
        StageRow row, double? rate, TimeUnit unit, bool reportErrors = true)
    {
        var family = row.ServiceFamily;
        double mean = rate is > 0 ? 1.0 / rate.Value : double.NaN;

        void Refuse(string message)
        {
            if (reportErrors)
            {
                row.InlineError = message;
            }
        }

        switch (family)
        {
            case DistributionFamily.Exponential:
            case DistributionFamily.Deterministic:
                return new DistributionSpec(family, mean);

            case DistributionFamily.Normal:
            case DistributionFamily.Lognormal:
                if (!TryPositive(row.ServiceStdDev, out var stdDev))
                {
                    Refuse(
                        $"{family} needs a standard deviation greater than 0. For constant times choose Advanced → Deterministic. " +
                        $"You entered \"{row.ServiceStdDev ?? "blank"}\".");
                    return null;
                }

                // A spread is a duration: typed in the configuration's unit, stored
                // in minutes (R-UNIT-1). Phase 9P fixes the 60× mismatch that a
                // per-hour μ beside a per-minute σ used to create.
                return new DistributionSpec(family, mean, StdDev: ToMinutes(stdDev, unit));

            case DistributionFamily.Gamma:
                if (!TryPositive(row.ServiceShape, out var shape))
                {
                    Refuse(
                        "Gamma needs a shape k greater than 0. " +
                        $"You entered \"{row.ServiceShape ?? "blank"}\".");
                    return null;
                }

                // Scale is derived, never entered: it is the one value that makes the
                // sampler's mean (k·Scale) equal the mean the user asked for with μ.
                // k is unitless, so it is the one spread field that does NOT convert.
                return new DistributionSpec(family, mean, Shape: shape, Scale: mean / shape);

            case DistributionFamily.Uniform:
                if (!TryPositive(row.ServiceSpread, out var halfWidth))
                {
                    Refuse(
                        "Uniform needs a half-width w greater than 0. For constant times choose Advanced → Deterministic. " +
                        $"You entered \"{row.ServiceSpread ?? "blank"}\".");
                    return null;
                }

                double halfWidthMinutes = ToMinutes(halfWidth, unit);

                // A half-width at or beyond the mean drives the derived lower bound to
                // zero or below, and a negative service time is not a service time.
                // DistributionSpec only requires Min < Max, so nothing downstream would
                // catch it — the run would quietly sample negative durations and every
                // wait time derived from them would be wrong. Refuse it here, where the
                // mean is known; the blur check cannot do this, because it would have to
                // re-derive the mean from the row's own μ and risk disagreeing with this.
                //
                // Both numbers in the message are minutes: the comparison is in minutes,
                // so reporting the typed value in its own unit would make a correct
                // refusal read like an arithmetic mistake.
                if (halfWidthMinutes >= mean)
                {
                    Refuse(
                        $"Uniform needs a half-width w less than the mean service time " +
                        $"({mean:0.####} min), or Min would be 0 or negative. " +
                        $"You entered {halfWidthMinutes:0.####} min.");
                    return null;
                }

                // Bounds derived from mean ± half-width, so a symmetric spread about the
                // user's μ is guaranteed rather than typed twice and able to disagree.
                return new DistributionSpec(
                    family, mean,
                    Min: mean - halfWidthMinutes,
                    Max: mean + halfWidthMinutes);

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(row), family, "Unsupported service distribution family.");
        }
    }

    /// <summary>
    /// Parses a spread parameter the user typed, accepting only a strictly positive
    /// number. Blank and malformed both fail: the sampler factory rejects a zero or
    /// negative shape, scale or half-width, and a negative half-width would also make
    /// the derived Min exceed the derived Max.
    /// </summary>
    /// <param name="text">The raw field text.</param>
    /// <param name="value">The parsed value when the text is a positive number.</param>
    /// <returns>True when <paramref name="value"/> was set.</returns>
    private static bool TryPositive(string? text, out double value)
    {
        if (double.TryParse(text, out var parsed) && parsed > 0)
        {
            value = parsed;
            return true;
        }

        value = 0.0;
        return false;
    }

    /// <summary>
    /// Converts a user-entered value to the engine's native per-minute scale
    /// (D-125): the value is divided by the minutes in one <paramref name="unit"/>.
    /// </summary>
    /// <remarks>
    /// Both converters exist and both handle all five members (Phase 9P, D-240).
    /// Adding <see cref="TimeUnit.Days"/> and <see cref="TimeUnit.Sessions"/> to the
    /// enum without adding them here would throw from a property getter the moment
    /// the user picked one, because the old form ended in
    /// <c>_ =&gt; throw new ArgumentOutOfRangeException</c> — a crash, not a wrong
    /// number (seam S1). They are asserted to be mutual inverses for every member,
    /// so a sixth unit cannot be added to one and forgotten in the other.
    /// </remarks>
    /// <param name="value">The value in <paramref name="unit"/>.</param>
    /// <param name="unit">The unit the value is expressed in.</param>
    /// <returns>The same quantity per minute.</returns>
    private static double ToPerMinute(double value, TimeUnit unit) =>
        value / TimeUnits.MinutesPerUnit(unit);

    /// <summary>
    /// The inverse of <see cref="ToPerMinute"/>: a duration in minutes expressed in
    /// <paramref name="unit"/>.
    /// </summary>
    /// <param name="value">The duration in minutes.</param>
    /// <param name="unit">The unit to express it in.</param>
    /// <returns>The same duration in <paramref name="unit"/>.</returns>
    private static double ToMinutes(double value, TimeUnit unit) =>
        value * TimeUnits.MinutesPerUnit(unit);

    private static bool AllPartsPositive(string value) =>
        value.Split(',')
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .All(part => double.TryParse(part, out var rate) && rate > 0);
}

/// <summary>
/// Arrival-window presets for the Horizon section's DIAGNOSTIC mode (D-174).
/// </summary>
/// <remarks>
/// This type was <c>TimeSpanPreset</c>, and its day-or-longer members drove a
/// calendar run's generator-day count. That coupling is withdrawn: a calendar
/// run's length is the <c>Days</c> field and nothing else, so a preset that can
/// only be expressed in minutes has nothing to say about it. The rename is the
/// point — the old name is a claim about scope that the type no longer has.
/// </remarks>
public enum DiagnosticDurationPreset
{
    /// <summary>60 simulated minutes. The default (D-174 ruling 6).</summary>
    OneHour,
    /// <summary>15 simulated minutes — long enough to see a few patients clear the network.</summary>
    FifteenMinutes,
    /// <summary>A user-entered number of arrival-window minutes.</summary>
    CustomMinutes,
}
