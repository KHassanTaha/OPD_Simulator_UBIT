using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Views;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 6 guide frame evidence (D-089, D-166, AGENTS §18): the Help tab at the
/// production window size, with the section list, the search box and a rendered
/// section on screen together. New filename; existing evidence is append-only.
/// </summary>
public class Phase6GuideScreenshot
{
    [AvaloniaFact]
    public void Render_HelpGuide_SavePhase6GuidePng()
    {
        // No size override: MainWindow.axaml declares 1200×760 (D-166).
        var window = new MainWindow();
        window.Show();
        try
        {
            var tabs = window.FindControl<TabControl>("MainTabs")!;
            tabs.SelectedIndex = 3; // Help (Theory inserted at 2 by Phase 9Q)
            Dispatcher.UIThread.RunJobs();

            var guide = window.FindControl<GuidePanel>("GuideView")!;
            var body = guide.FindControl<StackPanel>("Body")!;
            var list = guide.GetVisualDescendants().OfType<ListBox>().Single();

            Assert.True(list.ItemCount > 1, "the guide must list more than one section");
            Assert.NotEmpty(body.Children);
            Assert.True(guide.FindControl<TextBox>("SearchBox")!.IsEffectivelyVisible);

            Save(window, "phase-6-guide.png");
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
