using OpdSimulator.Core.Engine;

namespace OpdSimulator.Core.Tests;

/// <summary>
/// Tests for <see cref="UnstableStage.IsCapLimited"/> and the refusal message it
/// controls. The flag may only blame the daily cap when the cap actually withheld
/// demand; a cap that admitted everything is not the reason a stage is unstable.
/// </summary>
public class UnstableStageTests
{
    [Theory]
    [InlineData(0.4, 0.5, false)] // demand below the cap: the cap is not binding
    [InlineData(0.5, 0.5, false)] // exactly at the cap: nothing was withheld
    [InlineData(0.6, 0.5, true)]  // demand above the cap: the cap is binding
    public void IsCapLimited_IsTrueOnlyWhenOfferedDemandExceedsTheCap(
        double offered, double cap, bool expected)
    {
        var stage = new UnstableStage(
            "Screening", cap, 1, 0.2, 1.5,
            OfferedArrivalRate: offered, CapRate: cap);

        Assert.Equal(expected, stage.IsCapLimited);
    }

    [Fact]
    public void IsCapLimited_IsFalseWithoutACap()
    {
        var stage = new UnstableStage("Screening", 0.5, 1, 0.2, 2.5);

        Assert.False(stage.IsCapLimited);
    }

    [Fact]
    public void Message_NamesTheCapOnlyWhenItIsBinding()
    {
        var binding = new UnstableStage(
            "Screening", 0.5, 1, 0.2, 2.5,
            OfferedArrivalRate: 0.6, CapRate: 0.5);
        var notBinding = new UnstableStage(
            "Screening", 0.5, 1, 0.2, 2.5,
            OfferedArrivalRate: 0.4, CapRate: 0.5);

        Assert.Contains("before the daily cap",
            new UnstableSystemException(new[] { binding }).Message);
        Assert.DoesNotContain("before the daily cap",
            new UnstableSystemException(new[] { notBinding }).Message);
    }
}
