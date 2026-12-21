using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpdSimulator.App.Controls;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 6 guide shell contract (FR-UI-18, AGENTS §17.1): F1 opens the Help tab
/// and focuses the search box; Escape returns to the tab that was open before;
/// the selected section actually renders blocks. These are the keyboard rules
/// the old pre-rebuild guide had and the rebuild dropped.
/// </summary>
public class Phase6GuideTests
{
    [AvaloniaFact]
    public void F1_OpensHelp_FocusesSearch_AndRendersASection()
    {
        var window = new MainWindow();
        window.Show();
        var tabs = window.FindControl<TabControl>("MainTabs")!;
        var guide = window.FindControl<GuidePanel>("GuideView")!;

        window.KeyPress(Key.F1, RawInputModifiers.None, PhysicalKey.F1, "");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, tabs.SelectedIndex);
        var search = guide.FindControl<TextBox>("SearchBox");
        Assert.NotNull(search);
        Assert.True(search!.IsFocused, "F1 must move focus to the guide search box");
        var body = guide.FindControl<StackPanel>("Body");
        Assert.NotNull(body);
        Assert.NotEmpty(body!.Children);

        window.Close();
    }

    [AvaloniaFact]
    public void Escape_ReturnsToTheTabThatWasOpenBeforeF1()
    {
        var window = new MainWindow();
        window.Show();
        var tabs = window.FindControl<TabControl>("MainTabs")!;
        tabs.SelectedIndex = 1;

        window.KeyPress(Key.F1, RawInputModifiers.None, PhysicalKey.F1, "");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, tabs.SelectedIndex);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, tabs.SelectedIndex);
        window.Close();
    }

    [AvaloniaFact]
    public void ConfigHelpIcon_OpensHelpAtTheMappedSection()
    {
        var window = new MainWindow();
        window.Show();
        var tabs = window.FindControl<TabControl>("MainTabs")!;
        var guide = window.FindControl<GuidePanel>("GuideView")!;
        var vm = (MainViewModel)window.DataContext!;
        vm.Config.NextStepCommand.Execute(null);
        window.UpdateLayout();
        var icon = window.GetVisualDescendants().OfType<InfoIcon>()
            .First(i => i.HelpAnchor == "inter-arrival-distribution");

        Assert.Equal(0, tabs.SelectedIndex);
        icon.RaiseEvent(new HelpRequestedEventArgs("inter-arrival-distribution"));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, tabs.SelectedIndex);
        Assert.Contains("Config fields", vm.Guide.Selected!.Title);
        Assert.True(guide.FindControl<TextBox>("SearchBox")!.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public void Search_HighlightsMatchesInTheRenderedBody()
    {
        var window = new MainWindow();
        window.Show();
        var tabs = window.FindControl<TabControl>("MainTabs")!;
        var guide = window.FindControl<GuidePanel>("GuideView")!;
        tabs.SelectedIndex = 3;
        Dispatcher.UIThread.RunJobs();

        var vm = (MainViewModel)window.DataContext!;
        vm.Guide.SelectedTitle = "Config fields explained";
        vm.Guide.SearchText = "distribution";
        Dispatcher.UIThread.RunJobs();

        var body = guide.FindControl<StackPanel>("Body")!;
        bool highlighted = body.Children.OfType<TextBlock>()
            .SelectMany(t => t.Inlines ?? Enumerable.Empty<Inline>())
            .OfType<Run>()
            .Any(r => r.Background is not null);
        Assert.True(highlighted, "a search match in the body must be highlighted");
        window.Close();
    }

    [AvaloniaFact]
    public void SearchBox_FiltersTheSectionList()
    {
        var window = new MainWindow();
        window.Show();
        var tabs = window.FindControl<TabControl>("MainTabs")!;
        var guide = window.FindControl<GuidePanel>("GuideView")!;
        tabs.SelectedIndex = 3;
        Dispatcher.UIThread.RunJobs();

        var list = guide.GetVisualDescendants().OfType<ListBox>().Single();
        int before = list.ItemCount;
        var vm = (OpdSimulator.App.ViewModels.GuideViewModel)guide.DataContext!;
        vm.SearchText = "preset";
        Dispatcher.UIThread.RunJobs();

        Assert.True(list.ItemCount < before, "a query must narrow the section list");
        window.Close();
    }
}
