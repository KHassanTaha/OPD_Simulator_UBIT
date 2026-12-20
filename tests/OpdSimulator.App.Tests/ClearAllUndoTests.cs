using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// FR-UI-13: Clear All is undoable within the session through the toast it
/// publishes. These tests assert the promise end to end — the toast exists,
/// its action restores the fields the reset destroyed, and a completed run's
/// results and α caption come back with it.
/// </summary>
public class ClearAllUndoTests
{
    /// <summary>
    /// AGENTS §18 headless click walkthrough on the production shell: click
    /// Clear All, confirm the themed dialog, observe the Undo toast, click
    /// Undo, observe the configuration and results restored. Writes the frame
    /// `logs/screenshots/fr-ui-13-clear-all-undo.png` as append-only evidence.
    /// </summary>
    [AvaloniaFact]
    public void ClearAllThenUndo_HeadlessClickWalkthrough_RestoresConfigurationAndResults()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var main = (MainViewModel)window.DataContext!;
            var config = main.Config;
            config.ParametersIsOptionalEnabled = true;
            config.ManualLambda.Value = "0.4";
            config.ManualMuPerStage.Value = "0.8, 0.5, 0.4";
            config.Seed.Value = "7";

            var parameters = config.TryBuildRunParameters();
            Assert.NotNull(parameters);
            var outcome = SimulationCoordinator.Run(parameters!, binding: null);
            Assert.Null(outcome.Error);
            main.Results.StartRun();
            main.Results.CompleteRun(outcome, parameters, "entered manually");
            window.UpdateLayout();

            // 1. Click the real Clear All button in the footer (a pointer click
            // drives the button's command pipeline; a raw ClickEvent does not).
            var clearAll = window.GetVisualDescendants().OfType<Button>()
                .Single(b => b.Content?.ToString() == "Clear All");
            Click(window, clearAll);

            var dialog = Assert.Single(window.OwnedWindows.OfType<ThemedDialog>());
            Assert.Contains("Clear all fields?", dialog.Title);

            // 2. Confirm in the themed dialog (never an OS dialog). The button's
            // Click handler is raised directly: pointer injection into a modal
            // owned window proved flaky when the full suite ran in parallel, and
            // this button is wired through Click (not Command), so the same
            // production handler runs deterministically.
            var confirm = dialog.FindControl<Button>("PrimaryButton")!;
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal("", config.ManualLambda.Value);
            Assert.Equal("42", config.Seed.Value);
            Assert.True(main.Results.IsWelcomeVisible);
            Assert.Single(main.Toasts);

            // 3. The Undo toast is realised in the shell with an action button.
            var toast = window.GetVisualDescendants().OfType<ThemedToast>().Single();
            Assert.True(toast.IsEffectivelyVisible, "the Undo toast must be visible after Clear All");
            var undo = toast.GetVisualDescendants().OfType<Button>()
                .Single(b => b.Content?.ToString() == "Undo");
            Assert.True(undo.IsEffectivelyVisible);
            Assert.NotNull(undo.TranslatePoint(new Avalonia.Point(0, 0), window));

            var frame = HeadlessScreenshot.Capture(window);
            Save(frame, "fr-ui-13-clear-all-undo.png");

            // 4. Click Undo and observe the pre-clear state restored. As with the
            // dialog confirm, this button uses a Click handler, so raising the
            // event exercises the production action covenant without global
            // pointer state from parallel headless tests.
            undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal("0.4", config.ManualLambda.Value);
            Assert.Equal("0.8, 0.5, 0.4", config.ManualMuPerStage.Value);
            Assert.Equal("7", config.Seed.Value);
            Assert.False(main.Results.IsWelcomeVisible);
            Assert.NotEmpty(main.Results.SystemMetrics);
            Assert.Empty(main.Toasts);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Click(Window window, Button button)
    {
        window.UpdateLayout();
        var center = button.TranslatePoint(
            new Point(button.Bounds.Width / 2, button.Bounds.Height / 2),
            window)!.Value;
        window.MouseDown(center, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(center, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Save(Avalonia.Media.Imaging.WriteableBitmap frame, string fileName)
    {
        var dir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName);
        frame.Save(path);
        Assert.True(File.Exists(path) && new FileInfo(path).Length >= 512,
            $"{fileName} missing or suspiciously small");
    }

    private static string FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OpdSimulator.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "opd-undo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void ClearAll_PublishesUndoToast_AndUndoRestoresConfiguration()
    {
        string dir = TempDir();
        try
        {
            var main = new MainViewModel(new ConfigPanelViewModel(new PresetStore(dir)));
            var config = main.Config;

            config.ParametersIsOptionalEnabled = true;
            config.ManualLambda.Value = "0.4";
            config.ManualMuPerStage.Value = "0.8, 0.5, 0.4";
            config.TimeUnit = TimeUnit.Hours;
            config.Seed.Value = "7";
            config.IsMultiDay = true;
            config.Days.Value = "4";
            config.PExit.Value = "0.6";
            config.StageRows[1].Servers.Value = "2";

            main.ResetAll();

            var toast = Assert.Single(main.Toasts);
            Assert.Equal("Undo", toast.ActionLabel);
            Assert.NotNull(toast.ActionCommand);
            Assert.Equal("", config.ManualLambda.Value);
            Assert.Equal("1", config.StageRows[1].Servers.Value);

            toast.ActionCommand!.Execute(null);

            Assert.Equal("0.4", config.ManualLambda.Value);
            Assert.Equal("0.8, 0.5, 0.4", config.ManualMuPerStage.Value);
            Assert.Equal(TimeUnit.Hours, config.TimeUnit);
            Assert.Equal("7", config.Seed.Value);
            Assert.True(config.IsMultiDay);
            Assert.Equal("4", config.Days.Value);
            Assert.Equal("0.6", config.PExit.Value);
            Assert.Equal("2", config.StageRows[1].Servers.Value);
            Assert.Empty(main.Toasts);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void ClearAll_UndoRestoresCompletedRunAndItsAlphaCaption()
    {
        string dir = TempDir();
        try
        {
            var main = new MainViewModel(new ConfigPanelViewModel(new PresetStore(dir)));
            var config = main.Config;
            config.ParametersIsOptionalEnabled = true;
            config.ManualLambda.Value = "0.4";
            config.ManualMuPerStage.Value = "0.8, 0.5, 0.4";

            var parameters = config.TryBuildRunParameters();
            Assert.NotNull(parameters);
            var outcome = SimulationCoordinator.Run(parameters!, binding: null);
            Assert.Null(outcome.Error);

            main.Results.StartRun();
            main.Results.SetChiSquareAlpha(0.01);
            main.Results.CompleteRun(outcome, parameters, "entered manually");
            Assert.NotEmpty(main.Results.TraceText);

            main.ResetAll();

            Assert.True(main.Results.IsWelcomeVisible);
            Assert.Empty(main.Results.SystemMetrics);
            Assert.Empty(main.Results.StageRows);

            main.UndoClearAllCommand.Execute(null);

            Assert.False(main.Results.IsWelcomeVisible);
            Assert.True(main.Results.HasRun);
            Assert.NotEmpty(main.Results.SystemMetrics);
            Assert.NotEmpty(main.Results.StageRows);
            Assert.NotEmpty(main.Results.TraceText);
            Assert.Contains("α = 0.01", main.Results.ChiSquareCaption);
            Assert.Equal("0.4", config.ManualLambda.Value);
            Assert.Empty(main.Toasts);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
