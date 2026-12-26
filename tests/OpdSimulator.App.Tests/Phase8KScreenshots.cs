using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App.Models;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Controls;
using OpdSimulator.App.Views;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 8K gate evidence: the four frames that show what 8K actually changed,
/// each captured headlessly from the real <see cref="MainWindow"/> through the
/// same seam <see cref="MainViewModel"/> uses.
/// <list type="bullet">
/// <item><c>phase-8k-per-stage-families.png</c> — three stages carrying three
/// DIFFERENT families at once, which is the thing 8J's single-family model could
/// not represent.</item>
/// <item><c>phase-8k-gg1-autofit.png</c> — a G/G/1 stage after the family search
/// ran, showing the fitted family and its chi-square p-value.</item>
/// <item><c>phase-8k-gamma-uniform-parameters.png</c> — the two families whose
/// spread is neither σ nor a rate: Gamma's shape k and Uniform's half-width w.</item>
/// </list>
/// <para>
/// AS IN EVERY PRIOR SCREENSHOT GATE, the <b>asserts are the proof and the frame is
/// the illustration</b>: this model cannot read a PNG, so visual inspection is
/// owner-required and is recorded as such in PROGRESS.md. Each test therefore
/// asserts the rendered widget state it is claiming to show — the badge text, the
/// per-family field visibility, the realised chart controls — not merely that a
/// file was written.
/// </para>
/// </summary>
public class Phase8KScreenshots
{
    [AvaloniaFact]
    public void Render_PerStageFamilies_SavePhase8kPerStageFamiliesPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 1700; // three stage rows, each with its Advanced setup open
        ((OpdSimulator.App.ViewModels.MainViewModel)window.DataContext!).Config.GoToStepCommand.Execute("1");
        window.Show();
        try
        {
            var main = RequireMain(window);
            var panel = main.Config;

            // Three different families, one per stage. Before 8K the panel carried a
            // single family for the whole run, so this state was unreachable.
            panel.StageRows[0].UseAdvancedSetup = true;
            panel.StageRows[0].ServiceFamily = DistributionFamily.Exponential;
            panel.StageRows[1].UseAdvancedSetup = true;
            panel.StageRows[1].ServiceFamily = DistributionFamily.Normal;
            panel.StageRows[2].UseAdvancedSetup = true;
            panel.StageRows[2].ServiceFamily = DistributionFamily.Lognormal;

            Assert.Equal(
                new[] { DistributionFamily.Exponential, DistributionFamily.Normal, DistributionFamily.Lognormal },
                panel.StageRows.Select(r => r.ServiceFamily));

            // Each row must reveal the spread input ITS family uses, and only that one.
            Assert.False(panel.StageRows[0].NeedsStdDev);
            Assert.True(panel.StageRows[1].NeedsStdDev);
            Assert.False(panel.StageRows[1].NeedsShape);
            Assert.True(panel.StageRows[2].NeedsStdDev);

            window.UpdateLayout();

            Assert.True(AnyFieldVisible(window, "stage-std-dev"),
                "the Normal/Lognormal rows must show their σ field");

            var frame = Capture(window, "phase-8k-per-stage-families.png");
            Assert.True(frame >= 512, "per-stage-families frame missing or suspiciously small");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Render_GG1AutoFitBadge_SavePhase8kGg1AutofitPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 1700;
        ((OpdSimulator.App.ViewModels.MainViewModel)window.DataContext!).Config.GoToStepCommand.Execute("1");
        window.Show();
        try
        {
            var main = RequireMain(window);
            var panel = main.Config;

            var variablePath = SamplePath("sample_3stage_gof.csv");
            Assert.True(
                DataAnalyzer.Analyze(variablePath).IsUsable,
                "the variable-variance fixture must analyse cleanly");
            panel.ApplyLoadedFile(variablePath);

            var screening = panel.StageRows[1];
            Assert.Null(screening.AutoFitBadge);

            // G/G/1 names no family: the search runs and the badge reports the decision.
            screening.SelectedModel = "G/G/1";

            Assert.NotNull(screening.AutoFitBadge);
            Assert.Contains("Best fit:", screening.AutoFitBadge);
            Assert.Equal("M/M/1", screening.SelectedModel);
            Assert.DoesNotContain("inf", screening.AutoFitBadge!, StringComparison.OrdinalIgnoreCase);
            AssertNoNonFiniteNumber(screening.AutoFitBadge!);

            window.UpdateLayout();

            // The badge must be realised in the visual tree, not merely set on the VM:
            // a badge bound to a collapsed container would satisfy every assert above.
            Assert.NotNull(FindByText(window, "Best fit:"));

            var frame = Capture(window, "phase-8k-gg1-autofit.png");
            Assert.True(frame >= 512, "gg1-autofit frame missing or suspiciously small");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Render_GammaAndUniformSpreadFields_SavePhase8kGammaUniformParametersPng()
    {
        var window = new MainWindow();
        window.Width = 1200;
        window.Height = 1700;
        ((OpdSimulator.App.ViewModels.MainViewModel)window.DataContext!).Config.GoToStepCommand.Execute("1");
        window.Show();
        try
        {
            var main = RequireMain(window);
            var panel = main.Config;

            // Gamma and Uniform are the two families whose spread is not a σ.
            panel.StageRows[0].UseAdvancedSetup = true;
            panel.StageRows[0].ServiceFamily = DistributionFamily.Gamma;
            panel.StageRows[0].ServiceShape = "2";
            panel.StageRows[1].UseAdvancedSetup = true;
            panel.StageRows[1].ServiceFamily = DistributionFamily.Uniform;
            panel.StageRows[1].ServiceSpread = "0.5";

            // Exactly one spread input per row: Gamma shows k and not w or σ.
            Assert.True(panel.StageRows[0].NeedsShape);
            Assert.False(panel.StageRows[0].NeedsSpread);
            Assert.False(panel.StageRows[0].NeedsStdDev);
            Assert.True(panel.StageRows[1].NeedsSpread);
            Assert.False(panel.StageRows[1].NeedsShape);
            Assert.False(panel.StageRows[1].NeedsStdDev);

            window.UpdateLayout();

            // Both fields must be realised on screen, and the σ field must not be.
            // Phase 9A made captions unit-dependent; anchors are the stable key.
            Assert.True(AnyFieldVisible(window, "stage-shape"));
            Assert.True(AnyFieldVisible(window, "stage-spread"));
            Assert.False(AnyFieldVisible(window, "stage-std-dev"));

            var frame = Capture(window, "phase-8k-gamma-uniform-parameters.png");
            Assert.True(frame >= 512, "gamma-uniform frame missing or suspiciously small");
        }
        finally
        {
            window.Close();
        }
    }


    private static MainViewModel RequireMain(Window window)
        => window.DataContext as MainViewModel
           ?? throw new InvalidOperationException("MainWindow must expose a MainViewModel DataContext");

    /// <summary>
    /// Finds a field by its stable HelpAnchor. Phase 9A made captions follow the
    /// unit and the rate/mean radio, so label text is no longer a test key.
    /// </summary>
    private static bool AnyFieldVisible(Window window, string anchor)
        => window.GetVisualDescendants().OfType<ValidatedField>()
            .Any(f => f.HelpAnchor == anchor && f.IsEffectivelyVisible);

    private static TextBlock? FindByText(Window window, string needle)
        => window.GetVisualDescendants()
            .OfType<TextBlock>()
            .FirstOrDefault(t => t.Text is not null && t.Text.Contains(needle, StringComparison.Ordinal));

    private static void AssertNoNonFiniteNumber(string text)
    {
        char[] separators = [' ', '(', ')', ',', '=', 'p'];
        foreach (string token in text.Split(separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (double.TryParse(token, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double value))
            {
                Assert.True(
                    !double.IsNaN(value) && !double.IsInfinity(value),
                    $"'{token}' in \"{text}\" is not a finite number");
            }
        }
    }

    private static long Capture(Window window, string fileName)
    {
        var frame = HeadlessScreenshot.Capture(window);
        var shotDir = Path.Combine(FindRepoRoot(AppContext.BaseDirectory), "logs", "screenshots");
        Directory.CreateDirectory(shotDir);
        var shotPath = Path.Combine(shotDir, fileName);
        frame.Save(shotPath);
        return new FileInfo(shotPath).Length;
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

    private static string SamplePath(string fileName)
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            var candidate = fileName == "sample_3stage_gof.csv" ? Path.Combine(dir, "tests", "Fixtures", fileName) : Path.Combine(dir, "samples", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new FileNotFoundException($"Sample file {fileName} not found above {AppContext.BaseDirectory}");
    }
}
