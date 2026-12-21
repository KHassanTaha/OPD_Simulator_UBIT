using System.Linq;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using OpdSimulator.App.Views;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 3 shell tests (feat/gui-rebuild gate): MainWindow is now the
/// TabControl shell — Simulation | Input | Theory | Help | About —
/// with the Simulation tab carrying the 380px-config / fill-results split.
/// Keyboard contract (AGENTS §16.7): the tab headers are the first focusable
/// element and arrow keys move selection between tabs.
/// </summary>
public class Phase3ShellTests
{
    /// <summary>Compact navigation must release horizontal space without changing tabs.</summary>
    [AvaloniaFact]
    public void CompactRailWidensResults()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var results = window.GetVisualDescendants().OfType<ResultsPanel>().Single();
            double before = results.Bounds.Width;
            var toggle = window.FindControl<Avalonia.Controls.Primitives.ToggleButton>("CompactRail")!;
            toggle.IsChecked = true;
            window.UpdateLayout();
            Assert.True(results.Bounds.Width > before + 70);
            Assert.Equal(0, Shell(window).SelectedIndex);
            var vm = (OpdSimulator.App.ViewModels.MainViewModel)window.DataContext!;
            vm.Config.SourceMode = OpdSimulator.App.Models.DataSourceMode.EnterManually;
            vm.Config.NextStepCommand.Execute(null);
            vm.Config.IsStagesSectionExpanded = true;
            vm.Config.ManualLambda.Value = "2";
            vm.Config.IsDiagnosticTrace = true;
            vm.Config.PExit.Value = "0.4";
            foreach (var row in vm.Config.StageRows)
            {
                row.Servers.Value = "1";
                row.MuValue = "1";
            }
            window.UpdateLayout();
            Assert.True(vm.Config.IsStep2);
            Assert.False(vm.Config.StartIsEnabled);
            Assert.Contains("ρ", vm.Config.StartBlockedBannerMessage);
            using var frame = HeadlessScreenshot.Capture(window);
            var path = System.IO.Path.Combine(System.AppContext.BaseDirectory, "compact-setup.png");
            frame.Save(path);
            using var saved = new Avalonia.Media.Imaging.Bitmap(path);
            Assert.Equal(frame.PixelSize, saved.PixelSize);
            toggle.IsChecked = false;
            window.UpdateLayout();
            Assert.Equal(before, results.Bounds.Width);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The fifth tab shares the welcome credits and survives a Help round trip.</summary>
    [AvaloniaFact]
    public void AboutShowsCreditsAndReturnsFromHelp()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var tabs = Shell(window);
            ((TabItem)tabs.Items[3]!).Focus();
            tabs.SelectedIndex = 3;
            window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            window.UpdateLayout();
            Assert.Equal(4, tabs.SelectedIndex);
            var panel = window.GetVisualDescendants().OfType<AboutPanel>().Single();
            var labels = panel.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("Syed Zayan Ali", labels);
            Assert.Contains(CourseInfo.Professor, labels);
            Assert.All(CourseInfo.Members, name => Assert.Contains(name, labels));
            Assert.Equal(2, panel.GetVisualDescendants().OfType<Image>().Count(i => i.Source != null));
            using var frame = HeadlessScreenshot.Capture(window);
            var path = System.IO.Path.Combine(System.AppContext.BaseDirectory, "clinic-about.png");
            frame.Save(path);
            using var saved = new Avalonia.Media.Imaging.Bitmap(path);
            Assert.Equal(frame.PixelSize, saved.PixelSize);
            window.KeyPressQwerty(PhysicalKey.F1, RawInputModifiers.None);
            Assert.Equal(3, tabs.SelectedIndex);
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Equal(4, tabs.SelectedIndex);
        }
        finally
        {
            window.Close();
        }
    }

    private static TabControl Shell(MainWindow window)
        => window.GetVisualDescendants().OfType<TabControl>().Single();

    private static string[] Headers(TabControl tabs)
        => tabs.Items.Cast<TabItem>()
               .Select(t => t.Header?.ToString() ?? "")
               .ToArray();

    [AvaloniaFact]
    public void MainWindow_HasFiveTabs_InExpectedOrder()
    {
        var window = new MainWindow();
        window.Show();

        var tabs = Shell(window);
        // Phase 9Q (FR-UI-44) inserts Theory between Input and Help; Help moves
        // from index 2 to 3. The old three-tab assertion would have passed with
        // Help silently occupying the new tab's slot.
        Assert.Equal(5, tabs.Items.Count);
        Assert.Equal(
            new[] { "Simulation", "Input", "Theory", "Help", "About" },
            Headers(tabs));

        window.Close();
    }

    [AvaloniaFact]
    public void SimulationTab_IsDefaultSelection()
    {
        var window = new MainWindow();
        window.Show();

        Assert.Equal(0, Shell(window).SelectedIndex);
        Assert.Equal("Simulation", (Shell(window).SelectedItem as TabItem)?.Header as string);

        window.Close();
    }

    [AvaloniaFact]
    public void SimulationTab_LaysOut380pxConfigAndFillResults()
    {
        var window = new MainWindow();
        window.Show();

        var tabs = Shell(window);
        window.UpdateLayout();

        // TabContent is hosted in the TabControl's content presenter, not inside
        // the TabItem subtree — search the window for the 3-column split.
        var grid = window.GetVisualDescendants().OfType<Grid>()
                         .First(g => g.ColumnDefinitions.Count == 3
                                  && g.ColumnDefinitions[0].Width.GridUnitType == GridUnitType.Pixel);

        Assert.Equal(GridUnitType.Pixel, grid.ColumnDefinitions[0].Width.GridUnitType);
        Assert.Equal(380d, grid.ColumnDefinitions[0].Width.Value);
        Assert.Equal(GridUnitType.Star, grid.ColumnDefinitions[2].Width.GridUnitType);

        window.Close();
    }

    [AvaloniaFact]
    public void Window_KeepsMinSize1100x700()
    {
        var window = new MainWindow();

        Assert.Equal(1100d, window.MinWidth);
        Assert.Equal(700d, window.MinHeight);
        Assert.Equal(WindowState.Maximized, window.WindowState);
    }

    [AvaloniaFact]
    public void ArrowKeys_MoveTabSelection_WhenHeaderFocused()
    {
        var window = new MainWindow();
        window.Show();

        var tabs = Shell(window);
        var firstHeader = (TabItem)tabs.Items[0]!;
        firstHeader.Focus();

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal(1, tabs.SelectedIndex);

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal(2, tabs.SelectedIndex);
        Assert.Equal("Theory", (tabs.SelectedItem as TabItem)?.Header as string);

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal(3, tabs.SelectedIndex);

        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal(2, tabs.SelectedIndex);

        window.Close();
    }
}