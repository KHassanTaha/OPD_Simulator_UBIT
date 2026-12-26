using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// FR-UI-19 panel behaviour (AGENTS §17.3): startup shows "(none)" and never
/// auto-loads a preset; choosing one loads it; saving writes the file where the
/// store says (D-186); a missing data file leaves the config loaded and names
/// the file to reselect. Each test uses its own temp preset directory so it
/// never touches the user's real ApplicationData presets.
/// </summary>
public sealed class Phase6PresetsTests
{
    private static Preset Sample(string name) => new()
    {
        Name = name,
        Config = new PresetConfig
        {
            SourceMode = "EnterManually",
            ParameterMode = "RateWise",
            TimeUnit = "Minutes",
            InterArrivalDistribution = "Exponential",
            ManualLambda = "0.3",
            StageCount = "2",
            Stages = new[]
            {
                new PresetStage { Name = "Reception", Servers = "1", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
                new PresetStage { Name = "Doctor", Servers = "2", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
            },
            RunMode = "ClinicDay",
            StartDay = "Monday",
            RandomSeed = "42",
            TraceLevel = "Detailed",
        },
    };

    private static string TempDir()
        => Path.Combine(Path.GetTempPath(), "OpdSimulatorPresetPanelTests", Guid.NewGuid().ToString("N"));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("could not find repo root");
    }

    [Fact]
    public void Startup_ShowsNone_EvenWhenPresetsExistOnDisk()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Saved"));

            var panel = new ConfigPanelViewModel(store);

            Assert.Equal(ConfigPanelViewModel.NoPresetLabel, panel.PresetNames[0]);
            Assert.Equal(ConfigPanelViewModel.NoPresetLabel, panel.SelectedPresetName);
            Assert.Contains("Saved", panel.PresetNames);
            // No auto-restore (FR-UI-21): the panel still holds its defaults.
            Assert.Null(panel.LoadedFileName);
            Assert.Equal("Exponential", panel.InterArrivalDistribution);
            Assert.Equal("FitFromData", panel.SourceMode.ToString());
            Assert.True(string.IsNullOrEmpty(panel.ManualLambda.Value));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SelectingAPreset_LoadsItsConfiguration()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("TwoStage"));
            var panel = new ConfigPanelViewModel(store);

            panel.SelectedPresetName = "TwoStage";

            Assert.Equal(ConfigPanelViewModel.EnterManuallyLabel, panel.SourceModeSelection);
            Assert.Equal("0.3", panel.ManualLambda.Value);
            Assert.Equal(2, panel.StageRows.Count);
            Assert.Equal("Reception", panel.StageRows[0].StageName);
            Assert.Equal("Doctor", panel.StageRows[1].StageName);
            Assert.Equal("2", panel.StageRows[1].Servers.Value);
            Assert.Equal("TwoStage", panel.SelectedPresetName);
            Assert.Contains("TwoStage", panel.PresetNames);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SavePreset_WritesTheJsonFileIntoTheStoreDirectory()
    {
        string dir = TempDir();
        try
        {
            var panel = new ConfigPanelViewModel(new PresetStore(dir));
            panel.ManualLambda.Value = "0.42";

            Assert.True(panel.SavePreset("My Clinic"));

            // D-186: assert the file at the path the store resolves, not only
            // the in-memory selection.
            string expectedPath = Path.Combine(dir, "My Clinic.json");
            Assert.True(File.Exists(expectedPath), $"expected preset file at {expectedPath}");
            var onDisk = new PresetStore(dir).Load("My Clinic");
            Assert.Equal("0.42", onDisk.Config!.ManualLambda);
            Assert.Equal("My Clinic", panel.SelectedPresetName);
            Assert.False(panel.PresetStatusIsError);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadPreset_MissingDataFile_KeepsTheConfigAndShowsTheInlineMessage()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var preset = Sample("Missing");
            preset.DataFile = Path.Combine(dir, "gone.csv");
            preset.Config!.ManualLambda = "0.7";
            store.Save(preset);
            var panel = new ConfigPanelViewModel(store);

            panel.SelectedPresetName = "Missing";

            Assert.Equal("0.7", panel.ManualLambda.Value);
            Assert.True(panel.PresetStatusIsError);
            Assert.Equal(ConfigPanelViewModel.MissingDataFileMessage, panel.PresetStatusMessage);
            Assert.Equal(ConfigPanelViewModel.MissingDataFileMessage, panel.DataStatus);
            Assert.Null(panel.LoadedFileName);
            Assert.Null(panel.LoadedFilePath);
            Assert.Null(panel.Binding);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadPreset_MissingDataFile_UnloadsAPreviouslyLoadedFile()
    {
        string dir = TempDir();
        try
        {
            string samplePath = Path.Combine(RepoRoot(), "samples", "sample_3stage_variable.csv");
            var store = new PresetStore(dir);
            var preset = Sample("MissingAfterLoad");
            preset.DataFile = Path.Combine(dir, "gone.csv");
            store.Save(preset);
            var panel = new ConfigPanelViewModel(store);
            panel.ApplyLoadedFile(samplePath);
            Assert.NotNull(panel.LoadedFileName);
            Assert.NotNull(panel.Binding);

            panel.SelectedPresetName = "MissingAfterLoad";

            Assert.Null(panel.LoadedFileName);
            Assert.Null(panel.LoadedFilePath);
            Assert.Null(panel.Binding);
            Assert.Equal(ConfigPanelViewModel.MissingDataFileMessage, panel.PresetStatusMessage);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadPreset_WithNoDataFile_ClearsPreviouslyLoadedData()
    {
        string dir = TempDir();
        try
        {
            string samplePath = Path.Combine(RepoRoot(), "samples", "sample_3stage_variable.csv");
            var store = new PresetStore(dir);
            store.Save(Sample("NoData"));
            var panel = new ConfigPanelViewModel(store);
            panel.ApplyLoadedFile(samplePath);
            Assert.NotNull(panel.LoadedFileName);

            panel.SelectedPresetName = "NoData";

            Assert.Null(panel.LoadedFileName);
            Assert.Null(panel.LoadedFilePath);
            Assert.Null(panel.Binding);
            Assert.False(panel.PresetStatusIsError);
            Assert.Equal("NoData", panel.SelectedPresetName);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadPreset_AppliesSavedViewPreferences()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var preset = Sample("ViewPrefs");
            preset.Config!.ManualLambda = "0.4";
            preset.View = new PresetView
            {
                VisibleWidgets = new[] { "metrics", "queueLength" },
                CollapsedSections = new[] { "parameters", "advanced" },
            };
            store.Save(preset);
            var panel = new ConfigPanelViewModel(store);
            IReadOnlyList<string>? appliedWidgets = null;
            panel.ApplyVisibleWidgets = keys => appliedWidgets = keys.ToArray();

            panel.SelectedPresetName = "ViewPrefs";

            Assert.Equal(new[] { "metrics", "queueLength" }, appliedWidgets);
            Assert.False(panel.IsParametersSectionExpanded);
            Assert.False(panel.IsAdvancedSectionExpanded);
            Assert.True(panel.IsModelSectionExpanded);
            Assert.True(panel.IsStagesSectionExpanded);
            Assert.True(panel.IsHorizonSectionExpanded);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SavePreset_CapturesViewPreferences()
    {
        string dir = TempDir();
        try
        {
            var panel = new ConfigPanelViewModel(new PresetStore(dir));
            panel.VisibleWidgetsAccessor = () => new[] { "metrics", "chiSquare" };
            panel.IsHorizonSectionExpanded = false;

            Assert.True(panel.SavePreset("Captured"));

            var saved = new PresetStore(dir).Load("Captured");
            Assert.Equal(new[] { "metrics", "chiSquare" }, saved.View!.VisibleWidgets);
            Assert.Equal(new[] { "horizon" }, saved.View.CollapsedSections);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ResultsPanel_ApplyVisibleWidgets_PersistsToThePreferencesFile()
    {
        string dir = TempDir();
        try
        {
            string file = Path.Combine(dir, "ui.json");
            var results = new ResultsPanelViewModel(WidgetPreferences.Load(file));

            results.ApplyVisibleWidgets(new[]
            {
                "metrics", "waitHistogram", "simulationVerification", "analyticalValidation",
            });

            Assert.True(results.ShowMetrics);
            Assert.True(results.ShowWaitHistogram);
            Assert.False(results.ShowChiSquare);
            Assert.False(results.ShowUtilisation);
            var fromDisk = WidgetPreferences.Load(file);
            Assert.Equal(
                new[] { "metrics", "waitHistogram" },
                fromDisk.VisibleWidgets);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Startup_IgnoresALegacyLastSessionFile()
    {
        string dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            var legacy = Sample("Legacy");
            legacy.Config!.ManualLambda = "0.99";
            File.WriteAllText(
                Path.Combine(dir, "_lastSession.json"),
                System.Text.Json.JsonSerializer.Serialize(legacy));
            var store = new PresetStore(dir);
            store.Save(Sample("Saved"));

            var panel = new ConfigPanelViewModel(store);

            Assert.Equal(ConfigPanelViewModel.NoPresetLabel, panel.SelectedPresetName);
            Assert.DoesNotContain(panel.PresetNames, n => n.Contains("lastSession", StringComparison.OrdinalIgnoreCase));
            Assert.True(string.IsNullOrEmpty(panel.ManualLambda.Value));
            Assert.Contains("Saved", panel.PresetNames);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void SavePresetButton_OpensPromptAndWritesThePreset()
    {
        string dir = TempDir();
        try
        {
            var vm = new ConfigPanelViewModel(new PresetStore(dir));
            vm.ManualLambda.Value = "0.42";
            var panel = new ConfigPanel { DataContext = vm };
            var host = new Window { Content = panel };
            host.Show();
            try
            {
                var save = panel.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") == "Save preset…");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                var dialog = Assert.Single(host.OwnedWindows.OfType<ThemedDialog>());
                Assert.NotNull(dialog.PromptBox);
                dialog.PromptBox!.Text = "Headless Walk";
                var primary = dialog.FindControl<Button>("PrimaryButton")!;
                primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                Assert.True(File.Exists(Path.Combine(dir, "Headless Walk.json")));
                Assert.Equal("Headless Walk", vm.SelectedPresetName);
                Assert.Contains("Headless Walk", vm.PresetNames);
                Assert.Equal(0.42, double.Parse(new PresetStore(dir).Load("Headless Walk").Config!.ManualLambda!,
                    System.Globalization.CultureInfo.InvariantCulture));
            }
            finally
            {
                host.Close();
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void CtrlO_OpensThePresetManagerDialog()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            window.KeyPress(Key.O, RawInputModifiers.Control, PhysicalKey.O, "o");
            Dispatcher.UIThread.RunJobs();

            var dialog = Assert.Single(window.OwnedWindows.OfType<PresetManagerDialog>());
            dialog.Close();
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LoadPreset_MissingDataFile_ShowsTheInlineMessageInThePanel()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var preset = Sample("MissingUi");
            preset.DataFile = Path.Combine(dir, "gone.csv");
            store.Save(preset);
            var vm = new ConfigPanelViewModel(store);
            var panel = new ConfigPanel { DataContext = vm };
            var host = new Window { Content = panel };
            host.Show();
            try
            {
                vm.SelectedPresetName = "MissingUi";
                Dispatcher.UIThread.RunJobs();

                var message = host.GetVisualDescendants().OfType<TextBlock>()
                    .FirstOrDefault(t => t.Text == ConfigPanelViewModel.MissingDataFileMessage);
                Assert.NotNull(message);
                Assert.True(message!.IsEffectivelyVisible);
                Assert.Contains("error", message.Classes);
            }
            finally
            {
                host.Close();
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void MainViewModel_MirrorsTheMissingPresetMessageToTheInputTab()
    {
        var vm = new MainViewModel();

        vm.Config.DataStatus = ConfigPanelViewModel.MissingDataFileMessage;

        Assert.Null(vm.Config.Binding);
        Assert.Equal(ConfigPanelViewModel.MissingDataFileMessage, vm.InputTab.StatusText);
    }

    [Fact]
    public void LoadPreset_ExistingDataFile_LoadsTheFileToo()
    {
        string dir = TempDir();
        try
        {
            string samplePath = Path.Combine(RepoRoot(), "samples", "sample_3stage_variable.csv");
            var store = new PresetStore(dir);
            var preset = Sample("WithData");
            preset.DataFile = samplePath;
            store.Save(preset);
            var panel = new ConfigPanelViewModel(store);

            panel.SelectedPresetName = "WithData";

            Assert.Equal("sample_3stage_variable.csv", panel.LoadedFileName);
            Assert.Equal(samplePath, panel.LoadedFilePath);
            Assert.False(panel.PresetStatusIsError);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
