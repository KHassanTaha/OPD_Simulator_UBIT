using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 6 preset frame evidence (D-089, D-166, AGENTS §18): the Simulation tab
/// at the production window size with the preset dropdown and its two actions
/// visible, starting at "(none)". New filename; existing evidence is append-only.
/// </summary>
public class Phase6PresetsScreenshot
{
    [AvaloniaFact]
    public void Render_SimulationTab_ShowsPresetControls_SavePhase6PresetsPng()
    {
        // No size override: MainWindow.axaml declares 1200×760 (D-166).
        var window = new MainWindow();
        window.Show();
        try
        {
            var vm = (MainViewModel)window.DataContext!;
            Assert.Equal(ConfigPanelViewModel.NoPresetLabel, vm.Config.SelectedPresetName);

            var save = window.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "") == "Save preset…");
            var manage = window.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "") == "Manage presets…");
            Assert.True(save.IsEffectivelyVisible);
            Assert.True(manage.IsEffectivelyVisible);

            Save(window, "phase-6-presets.png");
        }
        finally
        {
            window.Close();
        }
    }

    private static void Save(Window window, string fileName)
    {
        var frame = HeadlessScreenshot.Capture(window);
        var root = FindRepoRoot(AppContext.BaseDirectory);
        var shotDir = Path.Combine(root, "logs", "screenshots");
        Directory.CreateDirectory(shotDir);
        var path = Path.Combine(shotDir, fileName);
        frame.Save(path);

        Assert.True(File.Exists(path), $"screenshot missing: {path}");
        Assert.True(new FileInfo(path).Length >= 256,
            $"screenshot suspiciously small: {new FileInfo(path).Length} bytes");
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
               ?? throw new InvalidOperationException("could not locate OpdSimulator.sln from " + start);
    }
}
