using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using Serilog;

namespace OpdSimulator.App.Views;

/// <summary>
/// Attached property that labels every <see cref="ValidatedField"/> in the
/// config panel with its validation key. The code-behind uses it to route the
/// blur-time <c>FieldLostFocus</c> event to the exact validator on the view
/// model without a name-scope lookup per field.
/// </summary>
public sealed class ConfigPanelValidation
{
    /// <summary>Attached property identifying which validator a field feeds.</summary>
    public static readonly AttachedProperty<string?> ValidationKeyProperty =
        AvaloniaProperty.RegisterAttached<ConfigPanelValidation, Control, string?>(
            "ValidationKey", null);

    /// <summary>Sets the validation key on a field (used from AXAML).</summary>
    public static void SetValidationKey(Control element, string? value) =>
        element.SetValue(ValidationKeyProperty, value);

    /// <summary>Gets the validation key carried by a field.</summary>
    public static string? GetValidationKey(Control element) =>
        element.GetValue(ValidationKeyProperty);
}

/// <summary>
/// Phase-4 configuration panel. Owns no simulation logic: it forwards blur
/// validation to the <see cref="ConfigPanelViewModel"/> and confirms "Clear
/// All" through a themed dialog. Phase 7D moved the data-file picker to
/// <see cref="MainWindow"/> (one picker path) and the stage-mismatch actions
/// to the Input tab.
/// </summary>
public partial class ConfigPanel : UserControl
{
    private ConfigPanelViewModel? _vm;

    public ConfigPanel()
    {
        InitializeComponent();

        // All ValidatedField blur events bubble up to the panel; route them by
        // ValidationKey so blur-time validation stays on the view model.
        AddHandler(ValidatedField.FieldLostFocusEvent, OnFieldLostFocus);
        // FR-UI-18: a "?" icon anywhere in the panel opens the guide at its
        // section. The icon raises a bubbling routed event, so one handler here
        // covers every field control.
        AddHandler(InfoIcon.HelpRequestedEvent, OnHelpRequested);
        // Phase 8X: count real input, not passive focus, so a window that
        // focuses its first control on activation still starts without a banner.
        AddHandler(PointerPressedEvent, OnPanelInteraction, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnPanelInteraction, RoutingStrategies.Tunnel);
        // FR-UI-17: Enter in a validated field is an implicit submit. If the
        // Start gate is closed, validate every visible field and move focus to
        // the first offender rather than letting the key do nothing.
        AddHandler(KeyDownEvent, OnPanelKeyDown);
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>
    /// Marks the panel as used on the first click or key press inside it, which
    /// is when the Start-blocked banner becomes useful rather than noise.
    /// </summary>
    private void OnPanelInteraction(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.HasInteracted = true;
        }
    }

    private void OnHelpRequested(object? sender, HelpRequestedEventArgs e)
    {
        if (_vm is not null && !string.IsNullOrEmpty(e.Anchor))
        {
            _vm.RequestHelp(e.Anchor);
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null)
        {
            _vm.ClearAllRequested -= OnClearAllRequested;
        }

        _vm = DataContext as ConfigPanelViewModel;
        if (_vm is not null)
        {
            _vm.ClearAllRequested += OnClearAllRequested;
        }
    }

    private async void OnClearAllRequested(object? sender, EventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        var owner = this.GetVisualRoot() as Window;
        var result = await ThemedDialog.ShowMessageAsync(
            owner,
            "Clear all fields?",
            "Reset the configuration and the current results to the fresh-launch state?",
            "Clear",
            "Cancel");

        if (result != ThemedDialogResult.Primary)
        {
            return;
        }

        if (owner?.DataContext is MainViewModel main)
        {
            // Full reset (Phase 5c.4): config fields + uploaded file + results panel.
            main.ResetAll();
        }
        else
        {
            // Standalone host (controls demo / tests without a MainWindow): config only.
            _vm.ResetToDefaults();
        }
    }

    /// <summary>
    /// FR-UI-19: asks for a preset name, confirms an overwrite when the name is
    /// already in use, then saves the panel through the view model.
    /// </summary>
    private async void OnSavePresetClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is null)
        {
            return;
        }

        var owner = this.GetVisualRoot() as Window;
        var (result, name) = await ThemedDialog.ShowPromptAsync(
            owner,
            "Save preset",
            "Enter a name for this configuration. Letters, digits and spaces are kept; characters that are not allowed in file names are removed.",
            _vm.SelectedPresetName == ConfigPanelViewModel.NoPresetLabel ? string.Empty : _vm.SelectedPresetName ?? string.Empty,
            "Save");

        if (result != ThemedDialogResult.Primary || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        string sanitised = PresetNaming.Sanitize(name);
        if (sanitised.Length == 0)
        {
            _vm.SavePreset(name); // surfaces the store's empty-name guidance in the status line
            return;
        }

        if (_vm.PresetStore.Exists(sanitised))
        {
            var overwrite = await ThemedDialog.ShowMessageAsync(
                owner,
                "Overwrite preset?",
                $"A preset named '{sanitised}' already exists. Replace it with the current configuration?",
                "Overwrite",
                "Cancel");
            if (overwrite != ThemedDialogResult.Primary)
            {
                return;
            }
        }

        _vm.SavePreset(sanitised);
    }

    /// <summary>FR-UI-19: opens the Manage presets dialog.</summary>
    private async void OnManagePresetsClick(object? sender, RoutedEventArgs e)
        => await OpenPresetManagerAsync();

    /// <summary>
    /// Opens the Manage presets dialog over the current window (FR-UI-19) and
    /// refreshes the dropdown afterwards. Also reached by Ctrl+O (FR-UI-21).
    /// </summary>
    public async Task OpenPresetManagerAsync()
    {
        if (_vm is null || this.GetVisualRoot() is not Window owner)
        {
            return;
        }

        try
        {
            await PresetManagerDialog.ShowAsync(owner, _vm);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The preset manager dialog failed unexpectedly");
            await ThemedDialog.ShowMessageAsync(
                owner,
                "Preset error",
                "The preset manager could not be opened. Details were written to the application log.");
        }

        _vm.RefreshPresetNames(select: _vm.SelectedPresetName);
    }

    private void OnFieldLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not ValidatedField field || _vm is null)
        {
            return;
        }

        ValidateField(field);
    }

    /// <summary>Routes one ValidatedField's blur/submit validation to its view-model validator.</summary>
    /// <param name="field">The field whose validation key selects the validator.</param>
    private void ValidateField(ValidatedField field)
    {
        if (_vm is null)
        {
            return;
        }

        switch (ConfigPanelValidation.GetValidationKey(field))
        {
            case "manual-lambda":
                _vm.ValidateManualLambda();
                break;
            case "manual-mu":
                _vm.ValidateManualMuPerStage();
                break;
            case "p-exit":
                _vm.ValidatePExit();
                break;
            case "p-bypass":
                _vm.ValidatePBypass();
                break;
            case "significance-level":
                _vm.ValidateSignificanceLevel();
                break;
            case "arrival-spread":
                _vm.ValidateArrivalSpread();
                break;
            case "stage-count":
                _vm.ValidateStageCount();
                break;
            case "days":
                _vm.ValidateDays();
                break;
            case "daily-cap":
                _vm.ValidateDailyCap();
                break;
            case "horizon-minutes":
                _vm.ValidateCustomMinutes();
                break;
            case "seed":
                _vm.ValidateSeed();
                break;
            case "servers":
                (field.DataContext as StageRow)?.ValidateServers();
                break;
            case "stage-mu":
                (field.DataContext as StageRow)?.ValidateMu();
                break;

            // Phase 8K: all three spread inputs share one validator, because only one
            // of them is visible for the selected family and it validates whichever
            // parameter that family needs.
            case "stage-stddev":
            case "stage-shape":
            case "stage-spread":
                (field.DataContext as StageRow)?.ValidateSpread();
                break;
        }
    }

    /// <summary>Handles Enter in a validated field as an implicit start attempt.</summary>
    /// <param name="sender">The panel.</param>
    /// <param name="e">Key event data.</param>
    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm is null || e.Key != Key.Enter || e.Source is not TextBox source)
        {
            return;
        }

        if (!source.GetVisualAncestors().OfType<ValidatedField>().Any())
        {
            return;
        }

        e.Handled = true;
        if (!_vm.AttemptStart())
        {
            FocusFirstInvalidField();
        }
    }

    /// <summary>
    /// Submit-time validation (FR-UI-17): validates every visible in-use field so
    /// all offending fields are highlighted, then expands a collapsed section if
    /// needed and moves focus to the first offending field in visual/tab order.
    /// </summary>
    /// <returns>True when an offending field received focus.</returns>
    internal bool FocusFirstInvalidField()
    {
        if (_vm is null)
        {
            return false;
        }

        var fields = this.GetVisualDescendants().OfType<ValidatedField>().ToList();

        // Pass 1: validate all visible, in-use fields so every offender is red
        // before focus lands, not just the first one reached.
        foreach (var field in fields)
        {
            if (!field.IsEffectivelyEnabled || !field.IsEffectivelyVisible)
            {
                continue;
            }

            ValidateField(field);
        }

        // Pass 2: focus the first invalid control in tab order. A field that
        // already carries an error inside a collapsed section still counts and
        // gets its section expanded so it can take focus.
        foreach (var field in fields)
        {
            if (!field.IsEffectivelyEnabled || !field.HasError)
            {
                continue;
            }

            bool visible = field.IsEffectivelyVisible;
            bool inCollapsedSection = field.GetVisualAncestors()
                .OfType<CollapsibleSection>()
                .Any(section => !section.IsExpanded);

            if (!visible && !inCollapsedSection)
            {
                continue;
            }

            if (!visible)
            {
                foreach (var section in field.GetVisualAncestors().OfType<CollapsibleSection>())
                {
                    if (!section.IsExpanded)
                    {
                        section.IsExpanded = true;
                    }
                }

                UpdateLayout();
            }

            if (field.FocusInput())
            {
                return true;
            }
        }

        return false;
    }
}