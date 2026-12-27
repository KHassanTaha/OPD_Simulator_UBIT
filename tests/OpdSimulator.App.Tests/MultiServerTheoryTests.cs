using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using Xunit;

namespace OpdSimulator.App.Tests;

public class MultiServerTheoryTests
{
    [Fact]
    public void ErlangCAndVariability()
    {
        var vm = new TheoryTabViewModel { LambdaInput = "1", MuInput = "1" };
        Assert.Null(vm.Solution);
        vm.SelectedModel = "M/M/2";
        var r = vm.Solution!.Result;
        Assert.Equal(.5, r.Rho);
        Assert.Equal(1d / 3, r.P0, 10);
        Assert.Equal(1d / 3, r.PWait, 10);
        Assert.Equal(1d / 3, r.Wq, 10);
        Assert.Equal(4d / 3, r.L, 10);
        vm.SelectedModel = "M/G/2";
        vm.ServiceVariabilityInput = "0";
        Assert.Equal(1d / 6, vm.Solution!.Result.Wq, 10);
        Assert.Contains("approximation", vm.ApproximationNotice);
        vm.SelectedModel = "G/G/2";
        vm.ArrivalVariabilityInput = "2";
        Assert.Equal(2d / 3, vm.Solution!.Result.Wq, 10);
        Assert.DoesNotContain(vm.WorkedRows, row => row.Symbol == "P(wait)");
    }

    [Fact]
    public void TogglePreservesFamilyAndStaffing()
    {
        var vm = new TheoryTabViewModel { Family = "M/G" };
        Assert.False(vm.MultipleServers);
        vm.MultipleServers = true;
        vm.MultipleCount = 3;
        vm.MultipleCount = 4;
        Assert.Equal("M/G/3", vm.SelectedModel);
        vm.MultipleServers = false;
        Assert.Equal("M/G/1", vm.SelectedModel);
        vm.MultipleServers = true;
        Assert.Equal(3, vm.ServerCount);
    }

    [AvaloniaFact]
    public void ModelsRecoverFromInvalidInputAndResize()
    {
        var vm = new TheoryTabViewModel();
        var window = new Window { Content = new TheoryTab { DataContext = vm } };
        window.Show();
        try
        {
            foreach (var width in new[] { 620, 960, 1440 })
            foreach (var model in vm.ModelOptions)
            {
                window.Width = width;
                vm.SelectedModel = model;
                foreach (var bad in new[] { "", "0", "-1", "NaN", "1e999", "1e-320" })
                {
                    vm.MuInput = bad;
                    Assert.Null(vm.Solution);
                }
                vm.MuInput = "1";
                window.UpdateLayout();
                var dropdown = window.GetVisualDescendants().OfType<ComboBox>().First();
                Assert.Equal(model, Assert.IsType<TheoryModelChoice>(dropdown.SelectedItem).Label);
                Assert.Contains(dropdown.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == model);
                Assert.Equal(new[] { $"M/M/{vm.ServerCount}", $"M/G/{vm.ServerCount}", $"G/G/{vm.ServerCount}" }, dropdown.Items.Cast<TheoryModelChoice>().Select(choice => choice.Label));
                Assert.Equal(.5 / vm.ServerCount, vm.Solution!.Result.Rho, 10);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AboutShowsSixLinkedInIcons()
    {
        var view = new AboutPanel { DataContext = new WelcomeCardViewModel() };
        var window = new Window { Content = view };
        window.Show();
        try
        {
            window.UpdateLayout();
            var links = view.GetVisualDescendants().OfType<HyperlinkButton>().Where(b => b.IsEffectivelyVisible).ToArray();
            Assert.Equal(6, links.Length);
            Assert.All(links, link =>
            {
                Assert.Equal("www.linkedin.com", link.NavigateUri!.Host);
                Assert.IsType<Border>(link.Content);
            });
        }
        finally { window.Close(); }
    }
}
