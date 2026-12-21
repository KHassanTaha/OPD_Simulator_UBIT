using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpdSimulator.App.ViewModels;

namespace OpdSimulator.App.Views;

/// <summary>
/// Root window of the OPD Clinic Queue Simulator. Phase 3 ships the shell:
/// header bar + TabControl (Simulation / Input / Help),
/// Simulation tab carries the 380px-config / fill-results split. Phase 7D
/// wires the shell's tab selection and the single data-file picker to the
/// view models.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Zero-based index of the Help tab in the four-tab shell (Phase 9Q inserted Theory at 2).</summary>
    private const int HelpTabIndex = 3;

    private int _tabBeforeHelp;

    public MainWindow()
    {
        InitializeComponent();

        if (DataContext is MainViewModel vm)
        {
            vm.TabSelectionChanged += OnTabSelectionChanged;
            vm.HelpRequested += OnHelpRequested;
            vm.PickDataFileAsync = PickDataFileAsync;
        }
    }

    /// <summary>
    /// Opens the Help tab at the clicked field's guide section and focuses the
    /// search box (FR-UI-18 deep links).
    /// </summary>
    private void OnHelpRequested(object? sender, string anchor)
    {
        if (MainTabs.SelectedIndex != HelpTabIndex)
        {
            _tabBeforeHelp = MainTabs.SelectedIndex;
            MainTabs.SelectedIndex = HelpTabIndex;
        }

        if (DataContext is MainViewModel vm)
        {
            vm.Guide.TryOpenAnchor(anchor);
        }

        Dispatcher.UIThread.Post(() => GuideView.FocusSearch());
    }

    /// <summary>
    /// F1 opens the in-program guide and moves focus to its search box; Escape
    /// returns to the tab that was open before (AGENTS §17.1 keyboard contract).
    /// Ctrl+O opens the preset manager (FR-UI-21).
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.O && (e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            e.Handled = true;
            _ = ConfigView.OpenPresetManagerAsync();
            return;
        }

        if (e.Key == Key.F1)
        {
            if (MainTabs.SelectedIndex != HelpTabIndex)
            {
                _tabBeforeHelp = MainTabs.SelectedIndex;
                MainTabs.SelectedIndex = HelpTabIndex;
            }
            Dispatcher.UIThread.Post(() => GuideView.FocusSearch());
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && MainTabs.SelectedIndex == HelpTabIndex)
        {
            MainTabs.SelectedIndex = _tabBeforeHelp;
            MainTabs.Focus();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    /// <summary>Applies a view-model tab-selection request (RULING 2, Phase 7D).</summary>
    private void OnTabSelectionChanged(object? sender, int index) => MainTabs.SelectedIndex = index;

    /// <summary>
    /// The one file-picker path (RULING 3, Phase 7D): both the config panel's
    /// Upload button and the Input tab's Upload button route here through
    /// <see cref="MainViewModel.PickAndLoadDataFileAsync"/>.
    /// </summary>
    private async Task<string?> PickDataFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select patient data file",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Patient data (.xlsx / .csv)")
                {
                    Patterns = new[] { "*.xlsx", "*.csv" },
                },
            },
        });

        if (files.Count == 0)
        {
            return null;
        }

        return files[0].TryGetLocalPath() ?? files[0].Path.ToString();
    }

    private void OpenInput(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => MainTabs.SelectedIndex = 1;
}
