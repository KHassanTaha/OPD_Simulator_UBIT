using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using Serilog;

namespace OpdSimulator.App.Views;

/// <summary>
/// Modal dialog for loading, renaming, duplicating, deleting, importing and
/// exporting presets (FR-UI-19; AGENTS §17.2 "Manage…" surface). Styled with
/// the same theme resources as <see cref="ThemedDialog"/>.
/// </summary>
public sealed class PresetManagerDialog : Window
{
    private readonly ConfigPanelViewModel _config;
    private readonly ListBox _list = new() { MinHeight = 140 };

    /// <summary>Shows the dialog over <paramref name="owner"/>; changes are applied to <paramref name="config"/>.</summary>
    public static async Task ShowAsync(Window owner, ConfigPanelViewModel config)
    {
        var dialog = new PresetManagerDialog(config);
        await dialog.ShowDialog(owner);
    }

    private PresetManagerDialog(ConfigPanelViewModel config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));

        Title = "Manage presets";
        Width = 520;
        MinWidth = 440;
        Height = 400;
        CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = AppBrush("BrushBackgroundWindow");

        var inner = new Border
        {
            Background = AppBrush("BrushBackgroundPanel"),
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(24),
            Padding = new Thickness(24),
        };

        var root = new StackPanel { Spacing = 12 };

        root.Children.Add(new TextBlock
        {
            Text = "Saved clinic presets",
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
            Foreground = AppBrush("BrushTextPrimary"),
        });

        RefreshList();
        root.Children.Add(_list);

        var operations = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
        };
        operations.Children.Add(MakeButton("Load", OnLoad, tip: "Load the selected preset into the configuration panel"));
        operations.Children.Add(MakeButton("Rename…", OnRename, tip: "Change the selected preset's name"));
        operations.Children.Add(MakeButton("Duplicate…", OnDuplicate, tip: "Save a copy of the selected preset under a new name"));
        operations.Children.Add(MakeButton("Delete", OnDelete, tip: "Delete the selected preset after confirmation"));
        operations.Children.Add(MakeButton("Export…", OnExport, tip: "Save a copy of the selected preset as a JSON file"));
        operations.Children.Add(MakeButton("Import…", OnImport, tip: "Add a preset from an external JSON file"));
        root.Children.Add(operations);

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        footer.Children.Add(MakeButton("Close", Close, isPrimary: true, tip: "Close the preset manager (Escape)"));
        root.Children.Add(footer);

        inner.Child = root;
        Content = inner;
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    private static IBrush AppBrush(string key)
        => Application.Current?.Resources.TryGetResource(key, null, out var value) == true && value is IBrush brush
            ? brush
            : Brushes.White;

    private void RefreshList(string? select = null)
    {
        string? desired = select ?? Selected;
        IReadOnlyList<string> names;
        try
        {
            names = _config.PresetStore.List();
        }
        catch (PresetException ex)
        {
            Log.Error(ex, "Could not list presets while the manager dialog was open");
            names = Array.Empty<string>();
        }

        _list.ItemsSource = names;
        string? match = desired is null
            ? null
            : names.FirstOrDefault(n => string.Equals(n, desired, StringComparison.OrdinalIgnoreCase));
        _list.SelectedItem = match ?? names.FirstOrDefault();
    }

    private Window HostWindow => Owner as Window ?? (Window)TopLevel.GetTopLevel(this)!;

    private string? Selected => _list.SelectedItem as string;

    private void OnLoad()
    {
        if (Selected is null)
        {
            return;
        }
        _config.LoadPreset(Selected);
        Close();
    }

    private async void OnRename()
    {
        string? selected = Selected;
        if (selected is null)
        {
            return;
        }
        try
        {
            var owner = HostWindow;
            var (result, newName) = await ThemedDialog.ShowPromptAsync(
                owner, "Rename preset", $"Enter a new name for '{selected}'.", selected, "Rename");
            if (result != ThemedDialogResult.Primary || string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            _config.PresetStore.Rename(selected, newName);
            string renamed = PresetNaming.Sanitize(newName);
            string? configSelection = string.Equals(
                _config.SelectedPresetName, selected, StringComparison.OrdinalIgnoreCase)
                ? renamed
                : _config.SelectedPresetName;
            _config.RefreshPresetNames(select: configSelection);
            RefreshList(select: renamed);
        }
        catch (PresetException ex)
        {
            await ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await ShowUnexpected(ex, "renaming a preset");
        }
    }

    private async void OnDuplicate()
    {
        string? selected = Selected;
        if (selected is null)
        {
            return;
        }
        try
        {
            var owner = HostWindow;
            var (result, newName) = await ThemedDialog.ShowPromptAsync(
                owner, "Duplicate preset", $"Enter a name for the copy of '{selected}'.", selected + " (copy)", "Duplicate");
            if (result != ThemedDialogResult.Primary || string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            _config.PresetStore.Duplicate(selected, newName);
            string copied = PresetNaming.Sanitize(newName);
            string? configSelection = _config.SelectedPresetName;
            _config.RefreshPresetNames(select: configSelection);
            RefreshList(select: copied);
        }
        catch (PresetException ex)
        {
            await ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await ShowUnexpected(ex, "duplicating a preset");
        }
    }

    private async void OnDelete()
    {
        string? selected = Selected;
        if (selected is null)
        {
            return;
        }
        try
        {
            var owner = HostWindow;
            var result = await ThemedDialog.ShowMessageAsync(
                owner, "Delete preset", $"Delete the preset '{selected}'? This cannot be undone.", "Delete", "Keep");
            if (result != ThemedDialogResult.Primary)
            {
                return;
            }

            _config.PresetStore.Delete(selected);
            string? configSelection = string.Equals(
                _config.SelectedPresetName, selected, StringComparison.OrdinalIgnoreCase)
                ? null
                : _config.SelectedPresetName;
            _config.RefreshPresetNames(select: configSelection);
            RefreshList();
        }
        catch (PresetException ex)
        {
            await ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await ShowUnexpected(ex, "deleting a preset");
        }
    }

    private async void OnExport()
    {
        string? selected = Selected;
        if (selected is null)
        {
            return;
        }
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is null)
            {
                return;
            }

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export preset",
                SuggestedFileName = PresetNaming.Sanitize(selected) + ".json",
                FileTypeChoices = new[] { new FilePickerFileType("Preset JSON") { Patterns = new[] { "*.json" } } },
            });
            if (file?.TryGetLocalPath() is not { } path)
            {
                return;
            }

            _config.PresetStore.Export(selected, path);
        }
        catch (PresetException ex)
        {
            await ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await ShowUnexpected(ex, "exporting a preset");
        }
    }

    private async void OnImport()
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is null)
            {
                return;
            }

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import preset",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("Preset JSON") { Patterns = new[] { "*.json" } } },
            });
            if (files.Count == 0)
            {
                return;
            }

            string path = files[0].TryGetLocalPath() ?? string.Empty;
            string imported = _config.PresetStore.Import(path);
            string? configSelection = _config.SelectedPresetName;
            _config.RefreshPresetNames(select: configSelection);
            RefreshList(select: imported);
            var owner = HostWindow;
            await ThemedDialog.ShowMessageAsync(owner, "Imported", $"Preset '{imported}' was imported.");
        }
        catch (PresetException ex)
        {
            await ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            await ShowUnexpected(ex, "importing a preset");
        }
    }

    private Task ShowUnexpected(Exception ex, string operation)
    {
        Log.Error(ex, "Preset manager failed while {Operation}", operation);
        return ShowError(
            $"An unexpected error occurred while {operation}. Details were written to the application log.");
    }

    private Task ShowError(string message)
        => ThemedDialog.ShowMessageAsync(HostWindow, "Preset error", message);

    private static Button MakeButton(string label, Action onClick, bool isPrimary = false, string? tip = null)
    {
        var button = new Button
        {
            Content = label,
            MinWidth = 72,
            Classes = { isPrimary ? "PrimaryButton" : "GhostButton" },
        };
        if (tip is not null)
        {
            ToolTip.SetTip(button, tip);
        }
        button.Click += (_, _) => onClick();
        return button;
    }
}
