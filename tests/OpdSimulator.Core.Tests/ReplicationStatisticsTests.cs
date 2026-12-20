namespace OpdSimulator.Core.Tests;

using OpdSimulator.Core.Analytics;
using Xunit;

/// <summary>
/// Verifies the replication summary against hand-computed sample statistics
/// and textbook Student-t critical values (FR-VAL-5). The point is that the
/// interval is the small-sample t interval and not a z interval disguised as
/// one: with n = 2 the t interval is many times wider than 1.96 · SE, and
/// getting that wrong would make a two-replication study look more certain
/// than it is.
/// </summary>
public class ReplicationStatisticsTests
{
    [Fact]
    public void Summarise_SmallSample_MatchesHandComputedTInterval()
    {
        // n = 8, mean = 5, Σ(x−mean)² = 32, s = √(32/7) = 2.1380899.
        // SE = s/√8 = 0.7559289; t(0.975, df=7) = 2.3646243.
        // Half-width = 1.7874879; CI = [3.2125121, 6.7874879].
        double[] samples = { 2, 4, 4, 4, 5, 5, 7, 9 };

        ReplicationSummary summary = ReplicationStatistics.Summarise(samples);

        double expectedSd = Math.Sqrt(32.0 / 7.0);
        double expectedSe = expectedSd / Math.Sqrt(8.0);
        double expectedHalfWidth = 2.364624251592785 * expectedSe;

        Assert.Equal(8, summary.Count);
        Assert.Equal(5.0, summary.Mean, 12);
        Assert.Equal(expectedSd, summary.SampleStandardDeviation, 10);
        Assert.Equal(expectedSe, summary.StandardError, 10);
        Assert.Equal(0.95, summary.ConfidenceLevel, 12);
        Assert.Equal(2.3646243, summary.CriticalValue!.Value, 6);
        Assert.Equal(expectedHalfWidth, summary.HalfWidth!.Value, 9);
        Assert.Equal(5.0 - expectedHalfWidth, summary.Lower!.Value, 9);
        Assert.Equal(5.0 + expectedHalfWidth, summary.Upper!.Value, 9);

        // The same sample with a z = 1.96 interval would give 1.4816, which is
        // outside this test's tolerance — so the assertion rejects that model.
        Assert.NotEqual(1.96 * expectedSe, summary.HalfWidth!.Value, 3);
    }

    [Fact]
    public void Summarise_TwoReplications_UsesOneDegreeOfFreedomTValue()
    {
        // n = 2, values 0 and 10: mean = 5, s = √50 = 7.0710678,
        // SE = 5, t(0.975, df=1) = 12.7062047 → half-width = 63.5310.
        ReplicationSummary summary = ReplicationStatistics.Summarise(new[] { 0.0, 10.0 });

        Assert.Equal(2, summary.Count);
        Assert.Equal(5.0, summary.Mean, 12);
        Assert.Equal(Math.Sqrt(50.0), summary.SampleStandardDeviation, 10);
        Assert.Equal(5.0, summary.StandardError, 10);
        Assert.Equal(12.7062047, summary.CriticalValue!.Value, 6);
        Assert.Equal(63.5310237, summary.HalfWidth!.Value, 5);
        Assert.Equal(-58.5310237, summary.Lower!.Value, 5);
        Assert.Equal(68.5310237, summary.Upper!.Value, 5);
    }

    [Fact]
    public void Summarise_SingleReplication_ReturnsPointEstimateWithoutInterval()
    {
        ReplicationSummary summary = ReplicationStatistics.Summarise(new[] { 2.1393 });

        Assert.Equal(1, summary.Count);
        Assert.Equal(2.1393, summary.Mean, 12);
        Assert.Equal(0.0, summary.SampleStandardDeviation, 12);
        Assert.Equal(0.0, summary.StandardError, 12);
        Assert.Null(summary.CriticalValue);
        Assert.Null(summary.HalfWidth);
        Assert.Null(summary.Lower);
        Assert.Null(summary.Upper);
    }

    [Fact]
    public void Summarise_HigherConfidenceLevel_WidensTheInterval()
    {
        double[] samples = { 1.0, 2.0, 3.0, 4.0 };

        ReplicationSummary ninety = ReplicationStatistics.Summarise(samples, confidenceLevel: 0.90);
        ReplicationSummary ninetyFive = ReplicationStatistics.Summarise(samples, confidenceLevel: 0.95);

        Assert.Equal(0.90, ninety.ConfidenceLevel, 12);
        Assert.True(ninety.CriticalValue < ninetyFive.CriticalValue);
        Assert.True(ninety.HalfWidth < ninetyFive.HalfWidth);
        Assert.Equal(2.5, ninetyFive.Mean, 12);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Summarise_ConfidenceLevelOutOfRange_RefusesWithParameterName(double level)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => ReplicationStatistics.Summarise(new[] { 1.0, 2.0 }, level));

        Assert.Equal("confidenceLevel", ex.ParamName);
    }

    [Fact]
    public void Summarise_EmptySample_Refuses()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => ReplicationStatistics.Summarise(Array.Empty<double>()));

        Assert.Equal("samples", ex.ParamName);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Summarise_NonFiniteValue_RefusesRatherThanPoisoningTheMean(double bad)
    {
        var ex = Assert.Throws<ArgumentException>(
            () => ReplicationStatistics.Summarise(new[] { 1.0, bad, 3.0 }));

        Assert.Equal("samples", ex.ParamName);
        Assert.Contains("not finite", ex.Message);
    }
}
