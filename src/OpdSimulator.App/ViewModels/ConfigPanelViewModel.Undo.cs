namespace OpdSimulator.App.ViewModels;

using System;
using System.Collections.Generic;
using System.Linq;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.Core.Distributions;

/// <summary>
/// One stage row's non-input state, captured so Clear All can be undone
/// (FR-UI-13). The field values themselves are captured by
/// <see cref="PresetMapping"/>; this record carries what the preset schema
/// deliberately does not store: provenance, fitted values and the disclosure
/// text that tells the user where a number came from.
/// </summary>
internal sealed record StageRowUndoState(
    MuProvenance MuProvenance,
    FieldProvenance FamilyProvenance,
    double? FittedMuPerMinute,
    DistributionSpec? BestFitSpec,
    DistributionFamily? BestFitFamily,
    double BestFitAic,
    string? FitDisclosure,
    string? AutoFitBadge,
    string? FitOverrideWarning,
    string? MuOverrideWarning,
    string? DataCoverageWarning,
    string? ServiceStdDev,
    string? ServiceShape,
    string? ServiceSpread,
    bool UseAdvancedSetup,
    string SelectedModel,
    string? InlineError,
    bool MuHasError,
    string MuError);

/// <summary>
/// A complete in-memory snapshot of the configuration panel taken immediately
/// before "Clear All" resets it (FR-UI-13). It is deliberately not persisted:
/// the requirement only promises an undo "within the current session".
/// </summary>
internal sealed record ConfigUndoState(
    PresetConfig Config,
    string? SelectedPresetName,
    string? PresetStatusMessage,
    bool HasPresetStatus,
    bool PresetStatusIsError,
    DataBindingResult? Binding,
    string? LoadedFileName,
    string? LoadedFilePath,
    string DataStatus,
    FieldProvenance ArrivalFamilyProvenance,
    DistributionSpec? ArrivalBestFitSpec,
    DataFitCaption? ArrivalDataFitCaption,
    string? ArrivalFitDisclosure,
    string? ArrivalOverrideWarning,
    FieldProvenance PExitProvenance,
    FieldProvenance PBypassProvenance,
    string? PExitFitText,
    string? PBypassFitText,
    string? PExitOverrideWarning,
    string? PBypassOverrideWarning,
    StageListProvenance StageListProvenance,
    bool IsStageMismatchWarningVisible,
    string StageMismatchMessage,
    bool HasInteracted,
    IReadOnlyList<StageRowUndoState> Stages);

/// <summary>
/// Clear All's undo half (FR-UI-13). The capture/restore pair lives on the
/// panel that owns the state, so the window view model only has to keep the
/// snapshot and decide when to replay it.
/// </summary>
public partial class ConfigPanelViewModel
{
    /// <summary>
    /// Captures everything <see cref="ResetToDefaults"/> is about to destroy.
    /// The input values are captured through <see cref="PresetMapping"/>, which
    /// is already the lossless snapshot used by presets; the rest is the
    /// provenance and fit-disclosure state that presets intentionally omit.
    /// </summary>
    internal ConfigUndoState CaptureUndoState()
    {
        var stages = StageRows.Select(row => new StageRowUndoState(
            row.MuProvenance,
            row.FamilyProvenance,
            row.FittedMuPerMinute,
            row.BestFitSpec,
            row.BestFitFamily,
            row.BestFitAic,
            row.FitDisclosure,
            row.AutoFitBadge,
            row.FitOverrideWarning,
            row.MuOverrideWarning,
            row.DataCoverageWarning,
            row.ServiceStdDev,
            row.ServiceShape,
            row.ServiceSpread,
            row.UseAdvancedSetup,
            row.SelectedModel,
            row.InlineError,
            row.MuHasError,
            row.MuError)).ToList();

        return new ConfigUndoState(
            PresetMapping.Capture(this),
            SelectedPresetName,
            PresetStatusMessage,
            HasPresetStatus,
            PresetStatusIsError,
            Binding,
            LoadedFileName,
            LoadedFilePath,
            DataStatus,
            _arrivalFamilyProvenance,
            _arrivalBestFitSpec,
            _arrivalDataFitCaption,
            ArrivalFitDisclosure,
            ArrivalOverrideWarning,
            _pExitProvenance,
            _pBypassProvenance,
            PExitFitText,
            PBypassFitText,
            PExitOverrideWarning,
            PBypassOverrideWarning,
            _stageListProvenance,
            IsStageMismatchWarningVisible,
            StageMismatchMessage,
            HasInteracted,
            stages);
    }

    /// <summary>
    /// Replays a snapshot captured by <see cref="CaptureUndoState"/>. The loaded
    /// file is restored by reference rather than re-read, so undo is synchronous
    /// and cannot disagree with the file if it changed on disk since the load.
    /// The final <see cref="RaiseDataBindingChanged"/> re-syncs the Input tab and
    /// the fit charts from the restored binding.
    /// </summary>
    /// <param name="state">The snapshot to restore.</param>
    internal void RestoreUndoState(ConfigUndoState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // Restore the dropdown label without asking the store to load the preset
        // again: the field values below already are that preset's state.
        _suppressPresetSelection = true;
        try
        {
            SelectedPresetName = state.SelectedPresetName;
        }
        finally
        {
            _suppressPresetSelection = false;
        }

        PresetStatusMessage = state.PresetStatusMessage;
        HasPresetStatus = state.HasPresetStatus;
        PresetStatusIsError = state.PresetStatusIsError;

        // The same mapping a preset load uses, so there is one definition of
        // "the panel's input values" rather than a second copy that can drift.
        PresetMapping.Apply(state.Config, this);

        // The binding is restored by reference; DataStatus keeps the exact
        // sentence the user saw before Clear All (including "N issue(s) to
        // review", which re-analysing the file would have to reproduce).
        Binding = state.Binding;
        LoadedFileName = state.LoadedFileName;
        LoadedFilePath = state.LoadedFilePath;
        DataStatus = state.DataStatus;

        _arrivalFamilyProvenance = state.ArrivalFamilyProvenance;
        _arrivalBestFitSpec = state.ArrivalBestFitSpec;
        _arrivalDataFitCaption = state.ArrivalDataFitCaption;
        ArrivalFitDisclosure = state.ArrivalFitDisclosure;
        ArrivalOverrideWarning = state.ArrivalOverrideWarning;
        OnPropertyChanged(nameof(HasArrivalDataFit));

        _pExitProvenance = state.PExitProvenance;
        _pBypassProvenance = state.PBypassProvenance;
        PExitFitText = state.PExitFitText;
        PBypassFitText = state.PBypassFitText;
        PExitOverrideWarning = state.PExitOverrideWarning;
        PBypassOverrideWarning = state.PBypassOverrideWarning;

        _stageListProvenance = state.StageListProvenance;
        IsStageMismatchWarningVisible = state.IsStageMismatchWarningVisible;
        StageMismatchMessage = state.StageMismatchMessage;
        HasInteracted = state.HasInteracted;

        int count = Math.Min(state.Stages.Count, StageRows.Count);
        for (int i = 0; i < count; i++)
        {
            var row = StageRows[i];
            var saved = state.Stages[i];

            // Shape fields are not part of the preset schema, so they are
            // restored explicitly after Apply has set the family (which clears
            // shapes that belonged to the previous family).
            row.ServiceStdDev = saved.ServiceStdDev;
            row.ServiceShape = saved.ServiceShape;
            row.ServiceSpread = saved.ServiceSpread;

            row.MuProvenance = saved.MuProvenance;
            row.FamilyProvenance = saved.FamilyProvenance;
            row.FittedMuPerMinute = saved.FittedMuPerMinute;
            row.BestFitSpec = saved.BestFitSpec;
            row.BestFitFamily = saved.BestFitFamily;
            row.BestFitAic = saved.BestFitAic;
            row.FitDisclosure = saved.FitDisclosure;
            row.AutoFitBadge = saved.AutoFitBadge;
            row.FitOverrideWarning = saved.FitOverrideWarning;
            row.MuOverrideWarning = saved.MuOverrideWarning;
            row.DataCoverageWarning = saved.DataCoverageWarning;
            row.UseAdvancedSetup = saved.UseAdvancedSetup;
            row.RestoreModelState(saved.SelectedModel);
            row.InlineError = saved.InlineError;
            row.MuHasError = saved.MuHasError;
            row.MuError = saved.MuError;
        }

        // One recomputation pass after the bulk restore, so every derived label
        // and the Start gate describe the restored values rather than whichever
        // field happened to be written last.
        RefreshStageSourceLabels();
        RecomputeRho();
        RecomputeBlockingState();
        RaiseDataBindingChanged();
    }
}
