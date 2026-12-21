using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using OpdSimulator.App.Services;
using Serilog;

namespace OpdSimulator.App.ViewModels;

/// <summary>
/// Preset save/load state for the config panel (FR-UI-19, AGENTS §17.2). A
/// preset is JSON under the per-user ApplicationData directory; the dropdown
/// always starts at "(none)" because startup never auto-restores a preset
/// (FR-UI-21).
/// </summary>
public partial class ConfigPanelViewModel
{
    /// <summary>Dropdown entry shown when no preset is selected.</summary>
    public const string NoPresetLabel = "(none)";

    /// <summary>
    /// Inline message shown when a loaded preset references a data file that no
    /// longer exists (FR-UI-19).
    /// </summary>
    public const string MissingDataFileMessage =
        "The file referenced by this preset was not found. Please reselect it.";

    /// <summary>The preset store this panel reads and writes.</summary>
    public PresetStore PresetStore { get; }

    /// <summary>Preset names shown in the dropdown, starting with <see cref="NoPresetLabel"/>.</summary>
    public ObservableCollection<string> PresetNames { get; } = new();

    /// <summary>The preset currently selected in the dropdown, or "(none)".</summary>
    [ObservableProperty]
    private string? _selectedPresetName = NoPresetLabel;

    /// <summary>Status/error line shown under the preset controls.</summary>
    [ObservableProperty]
    private string? _presetStatusMessage;

    /// <summary>True when <see cref="PresetStatusMessage"/> has text to show.</summary>
    [ObservableProperty]
    private bool _hasPresetStatus;

    /// <summary>True when the status line reports an error (styled as a warning).</summary>
    [ObservableProperty]
    private bool _presetStatusIsError;

    /// <summary>
    /// Supplies the current results-widget keys when a preset is saved. Wired
    /// by <see cref="MainViewModel"/> to the Results panel; optional so config
    /// unit tests stay hermetic.
    /// </summary>
    public Func<IReadOnlyList<string>>? VisibleWidgetsAccessor { get; set; }

    /// <summary>
    /// Applies the results-widget keys saved in a preset. Wired by
    /// <see cref="MainViewModel"/> to the Results panel; optional so config
    /// unit tests stay hermetic.
    /// </summary>
    public Action<IReadOnlyList<string>>? ApplyVisibleWidgets { get; set; }

    private bool _suppressPresetSelection;

    /// <summary>
    /// Re-reads the store and rebuilds the dropdown. Called on construction and
    /// after any save/delete/rename/import so the list matches disk. A read
    /// failure is reported in the status line and leaves "(none)" selected
    /// rather than escaping into the UI.
    /// </summary>
    /// <param name="select">Name to select afterwards, or null for "(none)".</param>
    public void RefreshPresetNames(string? select = null)
    {
        _suppressPresetSelection = true;
        try
        {
            var desired = new List<string> { NoPresetLabel };
            desired.AddRange(PresetStore.List());
            ReconcilePresetNames(desired);

            string? match = select is null
                ? null
                : desired.FirstOrDefault(n
                    => string.Equals(n, select, StringComparison.OrdinalIgnoreCase));
            SelectedPresetName = match ?? NoPresetLabel;
        }
        catch (PresetException ex)
        {
            ReconcilePresetNames(new[] { NoPresetLabel });
            SelectedPresetName = NoPresetLabel;
            SetPresetStatus(ex.Message, isError: true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not refresh the preset list");
            ReconcilePresetNames(new[] { NoPresetLabel });
            SelectedPresetName = NoPresetLabel;
            SetPresetStatus(
                "The preset list could not be read. Details were written to the application log.",
                isError: true);
        }
        finally
        {
            _suppressPresetSelection = false;
        }
    }

    /// <summary>
    /// Brings <see cref="PresetNames"/> in line with the desired list without
    /// calling <see cref="ObservableCollection{T}.Clear"/>. Clearing the bound
    /// collection makes Avalonia's ComboBox drop its selection box item; when
    /// the user had just chosen a preset, the closed dropdown then showed the
    /// "(none)" placeholder even though the selection and status line were
    /// correct. Removing, inserting and moving only the entries that differ
    /// keeps an unchanged list untouched.
    /// </summary>
    private void ReconcilePresetNames(IReadOnlyList<string> desired)
    {
        for (int i = PresetNames.Count - 1; i >= 0; i--)
        {
            if (!desired.Contains(PresetNames[i]))
            {
                PresetNames.RemoveAt(i);
            }
        }

        for (int i = 0; i < desired.Count; i++)
        {
            if (i < PresetNames.Count && PresetNames[i] == desired[i])
            {
                continue;
            }

            int existing = -1;
            for (int j = i; j < PresetNames.Count; j++)
            {
                if (PresetNames[j] == desired[i])
                {
                    existing = j;
                    break;
                }
            }

            if (existing >= 0)
            {
                PresetNames.Move(existing, i);
            }
            else
            {
                PresetNames.Insert(i, desired[i]);
            }
        }
    }

    /// <summary>
    /// Choosing a name in the dropdown loads it. Choosing "(none)" clears any
    /// preset status line so a previous load message or missing-file warning
    /// does not linger after the user deselects the preset. Closing the dropdown
    /// without choosing (Escape) never raises this change, so a cancelled
    /// selection leaves the current configuration and selection untouched.
    /// </summary>
    partial void OnSelectedPresetNameChanged(string? value)
    {
        if (_suppressPresetSelection)
        {
            return;
        }

        if (string.IsNullOrEmpty(value) || value == NoPresetLabel)
        {
            SetPresetStatus("", isError: false);
            ClearPresetMissingFileStatus();
            return;
        }

        LoadPreset(value);
    }

    /// <summary>
    /// Drops a leftover missing-data preset warning once the user has supplied
    /// a file or cleared the file themselves. A preset load that is about to
    /// report its own outcome calls this before its final status is set.
    /// </summary>
    private void ClearStalePresetError()
    {
        if (PresetStatusIsError)
        {
            SetPresetStatus("", isError: false);
        }
    }

    /// <summary>
    /// Removes the missing-file message from the file status line when the
    /// preset that produced it is no longer selected. The warning belongs to
    /// the preset, so it must not outlive the selection that raised it.
    /// </summary>
    private void ClearPresetMissingFileStatus()
    {
        if (string.Equals(DataStatus, MissingDataFileMessage, StringComparison.Ordinal))
        {
            DataStatus = "No file loaded";
        }
    }

    /// <summary>
    /// Saves the current panel under <paramref name="name"/> (overwriting an
    /// existing file of the same sanitised name). Returns false and shows the
    /// reason in <see cref="PresetStatusMessage"/> on failure.
    /// </summary>
    public bool SavePreset(string name)
    {
        try
        {
            var viewKeys = VisibleWidgetsAccessor?.Invoke();
            var preset = new Preset
            {
                Name = name,
                Config = PresetMapping.Capture(this),
                DataFile = LoadedFilePath,
                View = new PresetView
                {
                    VisibleWidgets = viewKeys?.ToArray(),
                    CollapsedSections = CollapsedSectionKeys.ToArray(),
                },
            };
            PresetStore.Save(preset);
            RefreshPresetNames(select: preset.Name);
            SetPresetStatus($"Saved preset '{preset.Name}'.", isError: false);
            return true;
        }
        catch (PresetException ex)
        {
            SetPresetStatus(ex.Message, isError: true);
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Saving preset '{Name}' failed unexpectedly", name);
            SetPresetStatus(
                "The preset could not be saved. Details were written to the application log.",
                isError: true);
            return false;
        }
    }

    /// <summary>
    /// Loads a saved preset into the panel. A missing data file does not stop
    /// the config from loading: the stale data binding is cleared and the
    /// status line names the missing path so the user can reselect it
    /// (FR-UI-9, FR-UI-19).
    /// </summary>
    public void LoadPreset(string name)
    {
        try
        {
            // A missing-file warning from the previously selected preset no
            // longer applies once the user chooses a different one. A preset
            // that still cannot supply its file sets the message again below.
            ClearPresetMissingFileStatus();
            var preset = PresetStore.Load(name);
            if (preset.Config is not null)
            {
                PresetMapping.Apply(preset.Config, this);
            }

            if (preset.View is not null)
            {
                if (preset.View.CollapsedSections is not null)
                {
                    ApplyCollapsedSections(preset.View.CollapsedSections);
                }
                if (preset.View.VisibleWidgets is not null)
                {
                    ApplyVisibleWidgets?.Invoke(preset.View.VisibleWidgets);
                }
            }

            if (string.IsNullOrWhiteSpace(preset.DataFile))
            {
                ClearLoadedFile();
                SetPresetStatus($"Loaded preset '{name}'.", isError: false);
            }
            else if (File.Exists(preset.DataFile))
            {
                ApplyLoadedFile(preset.DataFile!);
                if (LoadedFilePath is not null)
                {
                    SetPresetStatus($"Loaded preset '{name}' and its data file.", isError: false);
                }
                else
                {
                    SetPresetStatus(
                        $"Preset '{name}' loaded, but its data file could not be used ({preset.DataFile}). Reselect it in the Input tab.",
                        isError: true);
                }
            }
            else
            {
                Log.Warning(
                    "Preset {PresetName} references a data file that no longer exists: {DataFile}",
                    name,
                    preset.DataFile);
                ClearLoadedFile();
                DataStatus = MissingDataFileMessage;
                SetPresetStatus(MissingDataFileMessage, isError: true);
            }

            RefreshPresetNames(select: preset.Name ?? name);
        }
        catch (PresetException ex)
        {
            SetPresetStatus(ex.Message, isError: true);
            RefreshPresetNames();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Loading preset '{Name}' failed unexpectedly", name);
            SetPresetStatus(
                "The preset could not be loaded. Details were written to the application log.",
                isError: true);
            RefreshPresetNames();
        }
    }

    /// <summary>
    /// Names of the configuration sections that are currently collapsed
    /// ("model", "parameters", "stages", "horizon", "advanced"), stored in a
    /// preset's <c>view.collapsedSections</c> (FR-UI-19).
    /// </summary>
    public IReadOnlyList<string> CollapsedSectionKeys
    {
        get
        {
            var keys = new List<string>();
            if (!IsModelSectionExpanded) { keys.Add("model"); }
            if (!IsParametersSectionExpanded) { keys.Add("parameters"); }
            if (!IsStagesSectionExpanded) { keys.Add("stages"); }
            if (!IsHorizonSectionExpanded) { keys.Add("horizon"); }
            if (!IsAdvancedSectionExpanded) { keys.Add("advanced"); }
            return keys;
        }
    }

    /// <summary>
    /// Restores collapsed section state from a preset. Unknown keys are
    /// ignored and a missing key means that section is expanded.
    /// </summary>
    /// <param name="collapsedKeys">Section keys saved in the preset.</param>
    public void ApplyCollapsedSections(IEnumerable<string> collapsedKeys)
    {
        var collapsed = new HashSet<string>(collapsedKeys, StringComparer.OrdinalIgnoreCase);
        IsModelSectionExpanded = !collapsed.Contains("model");
        IsParametersSectionExpanded = !collapsed.Contains("parameters");
        IsStagesSectionExpanded = !collapsed.Contains("stages");
        IsHorizonSectionExpanded = !collapsed.Contains("horizon");
        IsAdvancedSectionExpanded = !collapsed.Contains("advanced");
    }

    private void SetPresetStatus(string message, bool isError)
    {
        PresetStatusMessage = message;
        HasPresetStatus = !string.IsNullOrEmpty(message);
        PresetStatusIsError = isError;
    }
}
