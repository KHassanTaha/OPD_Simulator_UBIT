using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Built-in presets and the lifecycle of a preset selection. A preset is a
/// complete configuration: choosing one must replace the previous one cleanly,
/// choosing "(none)" must drop its messages, cancelling the dropdown must
/// change nothing, and Clear All must return the selection to "(none)".
/// </summary>
public sealed class PresetLifecycleTests
{
    private static string TempDir()
        => Path.Combine(Path.GetTempPath(), "OpdSimulatorPresetLifecycleTests", Guid.NewGuid().ToString("N"));

    private static Preset Sample(string name, string lambda = "0.3") => new()
    {
        Name = name,
        Config = new PresetConfig
        {
            SourceMode = "EnterManually",
            ParameterMode = "RateWise",
            TimeUnit = "Minutes",
            InterArrivalDistribution = "Exponential",
            ManualLambda = lambda,
            StageCount = "3",
            Stages = new[]
            {
                new PresetStage { Name = "Reception", Servers = "1", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
                new PresetStage { Name = "Screening", Servers = "2", Mu = "0.25", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
                new PresetStage { Name = "Doctor", Servers = "3", Mu = "0.2", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
            },
            RunMode = "ClinicDay",
            Days = "5",
            DailyCap = "85",
            StartDay = "Monday",
            Duration = "OneHour",
            CustomMinutes = "10000",
            RandomSeed = "42",
            TraceLevel = "Detailed",
            ParametersOptional = true,
        },
    };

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
    public void EnsureDefaultPresets_SeedsEveryBuiltIn_Once()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);

            store.EnsureDefaultPresets();

            var expected = BuiltInPresets.Create()
                .Select(p => p.Name!)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(expected, store.List());
            Assert.True(File.Exists(Path.Combine(dir, BuiltInPresets.MarkerFileName)));

            // Deleting a built-in is the user's choice; the marker stops the
            // next launch from putting it back.
            store.Delete(expected[0]);
            store.EnsureDefaultPresets();
            Assert.DoesNotContain(expected[0], store.List());
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void EnsureDefaultPresets_NeverOverwritesAUserFileWithTheSameName()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            string builtInName = BuiltInPresets.Create()[0].Name!;
            store.Save(Sample(builtInName, lambda: "0.99"));

            store.EnsureDefaultPresets();

            Assert.Equal("0.99", store.Load(builtInName).Config!.ManualLambda);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BuiltInPresets_EveryOnePassesTheStartGateAndRuns()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.EnsureDefaultPresets();
            var panel = new ConfigPanelViewModel(store);

            foreach (var preset in BuiltInPresets.Create())
            {
                string name = preset.Name!;
                panel.SelectedPresetName = name;

                Assert.Equal(name, panel.SelectedPresetName);
                Assert.True(panel.StartIsEnabled, $"{name}: {panel.StartBlockedMessage}");
                Assert.Equal(string.Empty, panel.StartBlockedMessage);

                var parameters = panel.TryBuildRunParameters();
                Assert.True(parameters is not null, $"{name}: TryBuildRunParameters returned null");

                var outcome = SimulationCoordinator.Run(parameters!, binding: null);
                Assert.True(outcome.Error is null, $"{name}: {outcome.Error}");
                Assert.True(outcome.Result is not null, $"{name}: no simulation result");
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SelectingNone_ClearsThePresetStatusAndTheMissingFileWarning()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var preset = Sample("Missing");
            preset.DataFile = Path.Combine(dir, "gone.csv");
            store.Save(preset);
            var panel = new ConfigPanelViewModel(store);

            panel.SelectedPresetName = "Missing";
            Assert.True(panel.PresetStatusIsError);
            Assert.Equal(ConfigPanelViewModel.MissingDataFileMessage, panel.DataStatus);

            panel.SelectedPresetName = ConfigPanelViewModel.NoPresetLabel;

            Assert.False(panel.HasPresetStatus);
            Assert.False(panel.PresetStatusIsError);
            Assert.Equal("No file loaded", panel.DataStatus);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SelectingAnotherPreset_ReplacesTheMissingFileWarning()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var missing = Sample("Missing");
            missing.DataFile = Path.Combine(dir, "gone.csv");
            store.Save(missing);
            store.Save(Sample("Good"));
            var panel = new ConfigPanelViewModel(store);

            panel.SelectedPresetName = "Missing";
            Assert.True(panel.PresetStatusIsError);

            panel.SelectedPresetName = "Good";

            Assert.False(panel.PresetStatusIsError);
            Assert.Equal("No file loaded", panel.DataStatus);
            Assert.Equal("0.3", panel.ManualLambda.Value);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadingAFile_ClearsTheMissingFilePresetWarning()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var missing = Sample("Missing");
            missing.DataFile = Path.Combine(dir, "gone.csv");
            store.Save(missing);
            var panel = new ConfigPanelViewModel(store);
            panel.SelectedPresetName = "Missing";
            Assert.True(panel.PresetStatusIsError);

            panel.ApplyLoadedFile(Path.Combine(RepoRoot(), "samples", "sample_3stage_variable.csv"));

            Assert.False(panel.HasPresetStatus);
            Assert.StartsWith("Loaded", panel.DataStatus);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ResetToDefaults_ClearsThePresetSelectionAndStatus()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Saved"));
            var panel = new ConfigPanelViewModel(store);
            panel.SelectedPresetName = "Saved";
            Assert.True(panel.HasPresetStatus);

            panel.ResetToDefaults();

            Assert.Equal(ConfigPanelViewModel.NoPresetLabel, panel.SelectedPresetName);
            Assert.False(panel.HasPresetStatus);
            Assert.False(panel.PresetStatusIsError);
            Assert.Equal("No file loaded", panel.DataStatus);
            Assert.True(string.IsNullOrEmpty(panel.ManualLambda.Value));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SelectingAPreset_ClearsARefusalBannerFromThePreviousConfiguration()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Saved"));
            var main = new MainViewModel(new ConfigPanelViewModel(store));
            main.Results.CompleteRun(new RunOutcome(
                null,
                Array.Empty<Models.FitReport>(),
                Array.Empty<string>(),
                SimulationCoordinator.DefaultExitProbability,
                0.0,
                "The previous configuration was refused."));
            Assert.True(main.Results.HasError);

            main.Config.SelectedPresetName = "Saved";

            Assert.False(main.Results.HasError);
            Assert.DoesNotContain("refused", main.Results.RunSummary, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LoadingAFile_ClearsARefusalBannerFromThePreviousRun()
    {
        string dir = TempDir();
        try
        {
            var main = new MainViewModel(new ConfigPanelViewModel(new PresetStore(dir)));
            main.Results.CompleteRun(new RunOutcome(
                null,
                Array.Empty<Models.FitReport>(),
                Array.Empty<string>(),
                SimulationCoordinator.DefaultExitProbability,
                0.0,
                "The previous configuration was refused."));
            Assert.True(main.Results.HasError);

            main.Config.ApplyLoadedFile(Path.Combine(RepoRoot(), "samples", "sample_3stage_variable.csv"));

            Assert.False(main.Results.HasError);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void PresetDropdown_EscapeCancelsWithoutChangingTheSelectionOrConfiguration()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Alpha", lambda: "0.2"));
            store.Save(Sample("Beta", lambda: "0.4"));
            var vm = new ConfigPanelViewModel(store);
            var panel = new ConfigPanel { DataContext = vm };
            var host = new Window { Content = panel, Width = 500, Height = 900 };
            host.Show();
            try
            {
                var dropdown = panel.GetVisualDescendants().OfType<DropdownField>()
                    .First(d => d.Label == "Preset");
                var combo = dropdown.FindDescendantOfType<ComboBox>()!;

                combo.SelectedItem = "Alpha";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Alpha", vm.SelectedPresetName);
                Assert.Equal("0.2", vm.ManualLambda.Value);

                // Highlight the next item, then cancel: Escape must leave the
                // committed selection and the configuration exactly as they were.
                combo.Focus();
                combo.IsDropDownOpen = true;
                host.UpdateLayout();
                host.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, "");
                Dispatcher.UIThread.RunJobs();
                host.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
                Dispatcher.UIThread.RunJobs();
                host.UpdateLayout();

                Assert.False(combo.IsDropDownOpen);
                Assert.Equal("Alpha", combo.SelectedItem);
                Assert.Equal("Alpha", vm.SelectedPresetName);
                Assert.Equal("0.2", vm.ManualLambda.Value);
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
    public void PresetDropdown_KeepsShowingTheLoadedPresetNameAfterTheListRefreshes()
    {
        // Why it matters: loading a preset used to rebuild the dropdown items
        // with Clear() during the selection commit. Avalonia then dropped the
        // ComboBox's selection box item, so the closed dropdown showed "(none)"
        // while the status line said a preset had loaded. The visible control,
        // not just the view-model property, must show the selected name.
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.EnsureDefaultPresets();
            var vm = new ConfigPanelViewModel(store);
            var panel = new ConfigPanel { DataContext = vm };
            var host = new Window { Content = panel, Width = 500, Height = 900 };
            host.Show();
            try
            {
                var dropdown = panel.GetVisualDescendants().OfType<DropdownField>()
                    .First(d => d.Label == "Preset");
                var combo = dropdown.FindDescendantOfType<ComboBox>()!;
                Dispatcher.UIThread.RunJobs();

                combo.IsDropDownOpen = true;
                host.UpdateLayout();
                int index = vm.PresetNames.IndexOf("Standard Clinic Day");
                Assert.True(index > 0);
                combo.SelectedIndex = index;
                combo.IsDropDownOpen = false;
                Dispatcher.UIThread.RunJobs();
                host.UpdateLayout();

                Assert.Equal("Standard Clinic Day", vm.SelectedPresetName);
                Assert.Equal("Standard Clinic Day", combo.SelectedItem);
                Assert.Equal("Standard Clinic Day", combo.SelectionBoxItem);
                var headerTexts = combo.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.IsEffectivelyVisible)
                    .Select(t => t.Text)
                    .ToArray();
                Assert.Contains("Standard Clinic Day", headerTexts);
                Assert.DoesNotContain(ConfigPanelViewModel.NoPresetLabel, headerTexts);

                // Choosing another preset must replace the displayed name too.
                combo.SelectedItem = "Busy Clinic Day";
                Dispatcher.UIThread.RunJobs();
                host.UpdateLayout();
                Assert.Equal("Busy Clinic Day", vm.SelectedPresetName);
                Assert.Equal("Busy Clinic Day", combo.SelectionBoxItem);

                // Choosing "(none)" must show the placeholder entry, not a stale name.
                combo.SelectedItem = ConfigPanelViewModel.NoPresetLabel;
                Dispatcher.UIThread.RunJobs();
                host.UpdateLayout();
                Assert.Equal(ConfigPanelViewModel.NoPresetLabel, vm.SelectedPresetName);
                Assert.Equal(ConfigPanelViewModel.NoPresetLabel, combo.SelectionBoxItem);

                // Saving under a new name changes the list and selects the new
                // entry; the closed dropdown must show the new name as well.
                vm.ManualLambda.Value = "0.42";
                Assert.True(vm.SavePreset("Zebra Clinic"));
                Dispatcher.UIThread.RunJobs();
                host.UpdateLayout();
                Assert.Equal("Zebra Clinic", vm.SelectedPresetName);
                Assert.Equal("Zebra Clinic", combo.SelectedItem);
                Assert.Equal("Zebra Clinic", combo.SelectionBoxItem);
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
}
