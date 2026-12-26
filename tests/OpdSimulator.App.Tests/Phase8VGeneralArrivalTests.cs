using System;
using Avalonia.Headless.XUnit;
using OpdSimulator.App.Models;
using OpdSimulator.App.ViewModels;
using OpdSimulator.App.Views;
using OpdSimulator.Core.Distributions;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Phase 8V — the arrival process is configurable (FR-STAT-5, D-211).
/// </summary>
/// <remarks>
/// The config tests assert the spec the form builds, because a dropdown that
/// changes a label without changing the distribution is exactly the defect this
/// phase exists to remove.
/// </remarks>
public class Phase8VGeneralArrivalTests
{

    /// <summary>Deleting a server count and retyping must update Start before focus moves.</summary>
    [AvaloniaFact]
    public void ScreeningServerEditsRecheckStartWithoutBlur()
    {
        var vm = ManualClinic();
        vm.HasInteracted = true;
        vm.ManualLambda.Value = "0.37125";
        var screening = vm.StageRows[1];
        screening.MuValue = "0.25";
        Assert.Contains("ρ = 1.485", vm.StartBlockedBannerMessage);
        Assert.False(vm.StartCalculationCommand.CanExecute(null));

        foreach (int count in new[] { 2, 3 })
        {
            screening.Servers.Value = "";
            Assert.Contains("Screening needs at least one server", vm.StartBlockedBannerMessage);
            Assert.False(vm.StartCalculationCommand.CanExecute(null));

            screening.Servers.Value = count.ToString();
            Assert.Equal(1.485 / count, screening.PreviewLoad!.Value, 8);
            Assert.True(vm.StartIsEnabled, vm.StartBlockedBannerMessage);
            Assert.Empty(vm.StartBlockedBannerMessage);
            Assert.True(vm.StartCalculationCommand.CanExecute(null));
        }

        screening.Servers.Value = "1";
        Assert.Contains("ρ = 1.485", vm.StartBlockedBannerMessage);
        Assert.False(vm.StartCalculationCommand.CanExecute(null));
    }

    private static ConfigPanelViewModel ManualClinic()
    {
        var vm = new ConfigPanelViewModel
        {
            SourceMode = DataSourceMode.EnterManually,
            AdvancedIsOptionalEnabled = true,
        };

        vm.ManualLambda.Value = "0.5";
        vm.PExit.Value = "0.4";
        foreach (var row in vm.StageRows)
        {
            row.MuValue = "1.0";
            row.Servers.Value = "1";
        }

        return vm;
    }

    [AvaloniaFact]
    public void GammaArrival_BuildsTheSpecAtTheResolvedRate()
    {
        var vm = ManualClinic();
        vm.InterArrivalDistribution = "Gamma";
        vm.ArrivalSpread.Value = "4";

        SimulationParameters? parameters = vm.TryBuildRunParameters();

        Assert.NotNull(parameters);
        DistributionSpec spec = Assert.IsType<DistributionSpec>(parameters!.ArrivalDistribution);
        Assert.Equal(DistributionFamily.Gamma, spec.Family);
        Assert.Equal(2.0, spec.Mean, 9); // 1 / λ
        Assert.Equal(4.0, spec.Shape!.Value, 9);
        Assert.Equal(0.5, 1.0 / spec.Mean, 9);
    }

    [AvaloniaFact]
    public void GammaArrival_WithoutSpread_BlocksStartAndSaysWhy()
    {
        var vm = ManualClinic();
        vm.InterArrivalDistribution = "Gamma";
        vm.ArrivalSpread.Value = "";

        Assert.False(vm.StartIsEnabled);
        Assert.Contains("arrival spread", vm.StartBlockedMessage, StringComparison.OrdinalIgnoreCase);

        vm.ArrivalSpread.Value = "4";

        Assert.True(vm.StartIsEnabled, vm.StartBlockedMessage);
    }

    [AvaloniaFact]
    public void UniformArrival_HalfWidthAtTheMean_IsRefused()
    {
        var vm = ManualClinic();
        vm.InterArrivalDistribution = "Uniform";
        vm.ArrivalSpread.Value = "2.0"; // mean inter-arrival is 2.0 → lower bound 0

        Assert.False(vm.StartIsEnabled);

        vm.ValidateArrivalSpread();
        Assert.True(vm.ArrivalSpread.HasError);
        Assert.Contains("less than the mean inter-arrival time", vm.ArrivalSpread.ErrorMessage);

        vm.ArrivalSpread.Value = "1.0";
        vm.ValidateArrivalSpread();
        Assert.False(vm.ArrivalSpread.HasError);
        Assert.True(vm.StartIsEnabled, vm.StartBlockedMessage);
    }

    [AvaloniaFact]
    public void ExponentialArrival_HidesTheSpreadFieldAndCarriesNoSpec()
    {
        var vm = ManualClinic();
        vm.InterArrivalDistribution = "Exponential";

        Assert.False(vm.ArrivalSpreadVisible);
        Assert.Null(vm.TryBuildRunParameters()!.ArrivalDistribution);
    }

}
