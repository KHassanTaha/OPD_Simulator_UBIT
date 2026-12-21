using System;
using System.IO;
using System.Linq;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Distributions;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// On-screen warnings describe the configuration that raised them. Once the
/// user fixes the field, changes the selection or loads a different file, the
/// old message must disappear instead of sitting above a configuration it no
/// longer describes.
/// </summary>
public sealed class StaleAlertClearingTests
{
    private static string TempDir()
        => Path.Combine(Path.GetTempPath(), "OpdSimulatorStaleAlertTests", Guid.NewGuid().ToString("N"));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("could not find repo root");
    }

    private static string SamplePath(string name)
        => Path.Combine(RepoRoot(), "samples", name);

    private static ConfigPanelViewModel LoadBuiltInPanel(string dir)
    {
        var store = new PresetStore(dir);
        store.EnsureDefaultPresets();
        var panel = new ConfigPanelViewModel(store);
        panel.SelectedPresetName = BuiltInPresets.Create()[0].Name!;
        return panel;
    }

    [Fact]
    public void EditingAnInput_ClearsARefusalBannerFromThePreviousConfiguration()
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

            main.Config.ManualLambda.Value = "0.5";

            Assert.False(main.Results.HasError);
            Assert.Null(main.Results.RunError);
            Assert.Equal(string.Empty, main.Results.RunSummary);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ChangingTheStageCountToMatchTheData_ClearsTheMismatchWarningOnBothTabs()
    {
        string dir = TempDir();
        try
        {
            var main = new MainViewModel(new ConfigPanelViewModel(new PresetStore(dir)));
            main.Config.ApplyLoadedFile(SamplePath("sample_patients.csv"));
            Assert.True(main.Config.IsStageMismatchWarningVisible);
            Assert.True(main.InputTab.HasStageMismatch);

            main.Config.StageCount.Value = "1";

            Assert.False(main.Config.IsStageMismatchWarningVisible);
            Assert.Equal(string.Empty, main.Config.StageMismatchMessage);
            Assert.False(main.InputTab.HasStageMismatch);

            main.Config.StageCount.Value = "3";

            Assert.True(main.Config.IsStageMismatchWarningVisible);
            Assert.True(main.InputTab.HasStageMismatch);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void EditingTheServerCount_ReGatesStartAndClearsTheBlockedBanner()
    {
        string dir = TempDir();
        try
        {
            var panel = LoadBuiltInPanel(dir);
            var row = panel.StageRows[0];
            panel.HasInteracted = true;
            Assert.True(panel.StartIsEnabled);

            row.Servers.Value = "0";

            Assert.False(panel.StartIsEnabled);
            Assert.NotEqual(string.Empty, panel.StartBlockedBannerMessage);

            row.ValidateServers();
            Assert.True(row.Servers.HasError);
            Assert.False(panel.StartIsEnabled);
            Assert.Contains("server count", panel.StartBlockedBannerMessage, StringComparison.OrdinalIgnoreCase);

            row.Servers.Value = "2";

            Assert.False(row.Servers.HasError);
            Assert.True(panel.StartIsEnabled);
            Assert.Equal(string.Empty, panel.StartBlockedBannerMessage);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ServerValidationErrorWithoutAValueChange_UpdatesTheStartGateImmediately()
    {
        string dir = TempDir();
        try
        {
            var panel = LoadBuiltInPanel(dir);
            var servers = panel.StageRows[0].Servers;

            servers.SetError("Servers must be a whole number of at least 1.");
            Assert.False(panel.StartIsEnabled);

            servers.ClearError();
            Assert.True(panel.StartIsEnabled);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void RenamingAStage_UpdatesTheBlockedBannerAndClearsARefusal()
    {
        string dir = TempDir();
        try
        {
            var main = new MainViewModel(new ConfigPanelViewModel(new PresetStore(dir)));
            main.Config.SourceMode = DataSourceMode.EnterManually;
            main.Config.ManualLambda.Value = "0.2";
            foreach (var row in main.Config.StageRows)
            {
                row.MuValue = "0.5";
            }

            main.Config.StageRows[1].MuValue = string.Empty;
            main.Config.HasInteracted = true;
            Assert.False(main.Config.StartIsEnabled);
            Assert.Contains("Screening has no μ", main.Config.StartBlockedBannerMessage, StringComparison.Ordinal);

            main.Results.CompleteRun(new RunOutcome(
                null,
                Array.Empty<Models.FitReport>(),
                Array.Empty<string>(),
                SimulationCoordinator.DefaultExitProbability,
                0.0,
                "The previous configuration was refused."));
            Assert.True(main.Results.HasError);

            main.Config.StageRows[1].StageName = "Triage";

            Assert.Contains("Triage has no μ", main.Config.StartBlockedBannerMessage, StringComparison.Ordinal);
            Assert.DoesNotContain("Screening has no μ", main.Config.StartBlockedBannerMessage, StringComparison.Ordinal);
            Assert.False(main.Results.HasError);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void EditingAServiceFamily_ClearsARefusalFromThePreviousShape()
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
                "The previous shape was refused."));
            Assert.True(main.Results.HasError);

            main.Config.StageRows[0].ServiceFamily = DistributionFamily.Normal;

            Assert.False(main.Results.HasError);
            Assert.Null(main.Results.RunError);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void CorrectingASpreadValue_ClearsTheInlineErrorBeforeBlur()
    {
        // Why it matters: a fixed field must stop looking wrong at once.
        // Waiting for blur leaves a red border and an error under text that
        // is already correct, which is the stale state this class exists to
        // prevent.
        var row = new StageRow
        {
            ServiceFamily = DistributionFamily.Gamma,
            ServiceShape = string.Empty,
        };

        row.ValidateSpread();
        Assert.True(row.HasInlineError);

        row.ServiceShape = "2";

        Assert.False(row.HasInlineError);
        Assert.Equal(string.Empty, row.InlineError);
    }

    [Fact]
    public void LoadingABuiltInPresetAfterAFile_DropsTheFileBindingAndStaleDataStatus()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.EnsureDefaultPresets();
            var main = new MainViewModel(new ConfigPanelViewModel(store));
            main.Config.ApplyLoadedFile(SamplePath("sample_patients.csv"));
            Assert.NotNull(main.Config.Binding);
            Assert.StartsWith("Loaded", main.Config.DataStatus);
            Assert.True(main.InputTab.HasFile);

            string presetName = BuiltInPresets.Create()[0].Name!;
            main.Config.SelectedPresetName = presetName;

            Assert.Null(main.Config.Binding);
            Assert.Null(main.Config.LoadedFileName);
            Assert.Equal("No file loaded", main.Config.DataStatus);
            Assert.False(main.InputTab.HasFile);
            Assert.False(main.Config.IsStageMismatchWarningVisible);
            Assert.False(main.Config.PresetStatusIsError);
            Assert.Contains(presetName, main.Config.PresetStatusMessage, StringComparison.Ordinal);
            Assert.True(main.Config.StartIsEnabled, main.Config.StartBlockedMessage);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
