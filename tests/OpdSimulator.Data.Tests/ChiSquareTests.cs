namespace OpdSimulator.Data.Tests;

using MathNet.Numerics.Distributions;
using MathNet.Numerics.Random;
using OpdSimulator.Data.Fitting;
using Xunit;

public class ChiSquareTests
{
    private static readonly double[] TieSample =
        Enumerable.Repeat(1.0, 39)
            .Concat(new[] { 2.0, 2.0, 2.0, 3.0, 3.0, 3.0, 4.0, 4.0, 5.0, 6.0, 7.0 })
            .ToArray();

    private static double[] ExponentialSamples(double rate, int seed, int count)
        => new Exponential(rate) { RandomSource = new MersenneTwister(seed) }
            .Samples()
            .Take(count)
            .ToArray();

    private static FittedDistribution CustomFit(
        Func<double, double> cdf,
        Func<double, double> inverseCdf)
        => new(
            "Custom",
            new Dictionary<string, double> { ["rate"] = 1.0 },
            new Exponential(1.0),
            cdf,
            inverseCdf,
            sampleSize: 30,
            logLikelihood: 0.0);

    [Fact]
    public void BinCount_FollowsSquareRootRule_ClampedToFiveAndTwenty()
    {
        Assert.Equal(5, BinSelector.BinCount(4));     // ceil(√4)=2 → clamp up to 5
        Assert.Equal(8, BinSelector.BinCount(60));    // ceil(√60)=8
        Assert.Equal(20, BinSelector.BinCount(10000)); // ceil(√10000)=100 → clamp down to 20
    }

    [Fact]
    public void EqualProbabilityEdges_AreOpenTailsWithExactInteriorQuantiles()
    {
        var samples = new[] { 1.0, 2.0, 3.0 };

        double[] edges = BinSelector.EqualProbabilityEdges(4, samples, p => p * 10.0);

        Assert.Equal(
            new[] { double.NegativeInfinity, 2.5, 5.0, 7.5, double.PositiveInfinity },
            edges);
        // No epsilon repair: every interior edge is the quantile function's value.
        Assert.Equal(2.5, edges[1]);
        Assert.Equal(5.0, edges[2]);
        Assert.Equal(7.5, edges[3]);
    }

    [Fact]
    public void EqualProbabilityEdges_RejectInvalidArguments()
    {
        var samples = new[] { 1.0, 2.0 };
        Func<double, double> inv = p => p;

        Assert.Throws<ArgumentNullException>(() => BinSelector.EqualProbabilityEdges(4, null!, inv));
        Assert.Throws<ArgumentNullException>(() => BinSelector.EqualProbabilityEdges(4, samples, null!));
        Assert.Throws<ArgumentException>(() => BinSelector.EqualProbabilityEdges(4, Array.Empty<double>(), inv));
        Assert.Throws<ArgumentException>(() => BinSelector.EqualProbabilityEdges(4, new[] { 1.0, double.NaN }, inv));
        Assert.Throws<ArgumentException>(() => BinSelector.EqualProbabilityEdges(4, new[] { 1.0, double.PositiveInfinity }, inv));
        Assert.Throws<ArgumentOutOfRangeException>(() => BinSelector.EqualProbabilityEdges(1, samples, inv));
    }

    [Fact]
    public void EqualProbabilityEdges_RejectNonFiniteOrNonIncreasingQuantiles()
    {
        var samples = new[] { 1.0, 2.0, 3.0 };

        Assert.Throws<InvalidOperationException>(() =>
            BinSelector.EqualProbabilityEdges(4, samples, p => p < 0.5 ? double.NaN : p * 10.0));
        Assert.Throws<InvalidOperationException>(() =>
            BinSelector.EqualProbabilityEdges(4, samples, _ => 5.0));
        Assert.Throws<InvalidOperationException>(() =>
            BinSelector.EqualProbabilityEdges(4, samples, p => 5.0 - p));
    }

    [Fact]
    public void ObservedFrequencies_OpenTailsCountEveryFiniteSampleOnce()
    {
        var samples = new[] { -100.0, 0.0, 1.0, 1.5, 2.0, 3.0, 4.0, 100.0 };
        var edges = new[]
        {
            double.NegativeInfinity, 1.0, 2.0, 3.0, double.PositiveInfinity,
        };

        int[] counts = BinSelector.ObservedFrequencies(samples, edges);

        // Bins are (lower, upper]: (-∞,1] gets {-100,0,1} = 3; (1,2] gets {1.5,2} = 2;
        // (2,3] gets {3} = 1; (3,+∞) gets {4,100} = 2.
        Assert.Equal(new[] { 3, 2, 1, 2 }, counts);
        Assert.Equal(samples.Length, counts.Sum());
    }

    [Fact]
    public void ObservedFrequencies_EverySampleFallsInABin()
    {
        var samples = new[] { 1.0, 2.0, 3.0, 9.0, 10.0 };
        var edges = new[] { 1.0, 4.0, 7.0, 10.0 };

        int[] counts = BinSelector.ObservedFrequencies(samples, edges);

        Assert.Equal(new[] { 3, 0, 2 }, counts);
        Assert.Equal(samples.Length, counts.Sum());
    }

    [Fact]
    public void Run_UsesFullSupportEqualProbabilityBins_AndCdfExpectedCounts()
    {
        var samples = ExponentialSamples(0.5, seed: 9, count: 2000);
        var fitted = new ExponentialFitter().Fit(samples);

        var result = ChiSquareTest.Run(samples, fitted, 0.05);

        Assert.False(result.RejectFit);
        Assert.Equal(20, result.Observed.Count);   // 2000 samples → 20 bins (clamped)
        Assert.Equal(18, result.DegreesOfFreedom);  // k − 1 − p = 20 − 1 − 1
        Assert.Equal(double.NegativeInfinity, result.BinEdges[0]);
        Assert.Equal(double.PositiveInfinity, result.BinEdges[^1]);
        Assert.Equal(21, result.BinEdges.Count);
        Assert.All(result.BinEdges.Skip(1).Take(19), edge => Assert.True(double.IsFinite(edge)));
        Assert.True(result.BinEdges.Zip(result.BinEdges.Skip(1), (a, b) => b > a).All(x => x));

        // Expected counts are the fitted CDF mass of each full-support bin, including
        // the open tails (0 mass below −∞, 1 mass above +∞).
        for (int i = 0; i < result.Observed.Count; i++)
        {
            double lower = i == 0 ? 0.0 : fitted.Cdf(result.BinEdges[i]);
            double upper = i == result.Observed.Count - 1 ? 1.0 : fitted.Cdf(result.BinEdges[i + 1]);
            Assert.Equal(samples.Length * (upper - lower), result.Expected[i], 8);
        }

        Assert.Equal(samples.Length, result.Observed.Sum());
        Assert.Equal(samples.Length, result.Expected.Sum(), 8);
    }

    [Fact]
    public void Run_TiesSample_DoesNotManufactureEpsilonBins()
    {
        // 50 observations with 39 at exactly 1.0: the old sample-min outer edge put
        // the first quantiles below the minimum and repaired them with +1e-9 steps.
        // The corrected binner keeps ±∞ tails and the fitted quantiles untouched.
        var fitted = new ExponentialFitter().Fit(TieSample);
        int bins = Math.Min(BinSelector.BinCount(TieSample.Length), TieSample.Length / 5);

        var result = ChiSquareTest.Run(TieSample, fitted, 0.05);

        Assert.Equal(8, bins);
        Assert.Equal(double.NegativeInfinity, result.BinEdges[0]);
        Assert.Equal(double.PositiveInfinity, result.BinEdges[^1]);
        for (int i = 1; i < bins; i++)
        {
            Assert.True(double.IsFinite(result.BinEdges[i]));
            Assert.Equal(fitted.InverseCdf((double)i / bins), result.BinEdges[i]);
            if (i > 1)
            {
                Assert.True(result.BinEdges[i] > result.BinEdges[i - 1]);
                Assert.True(result.BinEdges[i] - result.BinEdges[i - 1] > 1e-8,
                    "distinct quantile edges must not collapse to epsilon spacing");
            }
        }

        Assert.Equal(TieSample.Length, result.Observed.Sum());
        Assert.Equal(TieSample.Length, result.Expected.Sum(), 8);
        foreach (double expected in result.Expected)
        {
            Assert.True(expected >= 5.0 - 1e-8);
        }

        // The verdict itself is not forced: 78 % of the mass at one point is a real
        // mismatch for a continuous exponential, not a binning artefact.
        Assert.Equal("Reject", result.Decision);
    }

    [Fact]
    public void Run_InteriorEdgesMayFallBelowObservedMinimum_WithoutClamping()
    {
        // The open lower tail must keep its probability mass even when the observed
        // minimum lies above the first fitted quantiles; clamping the outer edge to
        // the sample minimum would misstate E[0].
        var samples = ExponentialSamples(0.5, seed: 7, count: 50)
            .Select(x => x + 1.0)
            .ToArray();
        var fitted = new ExponentialFitter().Fit(samples);

        var result = ChiSquareTest.Run(samples, fitted, 0.05);

        Assert.Equal(double.NegativeInfinity, result.BinEdges[0]);
        Assert.True(result.BinEdges[1] < samples.Min());
        Assert.Equal(samples.Length * fitted.Cdf(result.BinEdges[1]), result.Expected[0], 8);
        Assert.Equal(samples.Length, result.Expected.Sum(), 8);
    }

    [Fact]
    public void Run_CapsBinCountAtNOverFive_SoEveryExpectedCountIsAtLeastFive()
    {
        var samples = ExponentialSamples(0.5, seed: 5, count: 20);
        var fitted = new ExponentialFitter().Fit(samples);

        var result = ChiSquareTest.Run(samples, fitted, 0.05);

        Assert.Equal(4, result.Observed.Count); // min(ceil(√20)=5, 20/5=4)
        Assert.Equal(2, result.DegreesOfFreedom);
        Assert.All(result.Expected, e => Assert.True(e >= 5.0 - 1e-8));
        Assert.Equal(20, result.Expected.Sum(), 8);
    }

    [Fact]
    public void Run_InsufficientDegreesOfFreedom_ThrowsInsteadOfReturningAVerdict()
    {
        var samples = ExponentialSamples(0.5, seed: 3, count: 10);
        var fitted = new ExponentialFitter().Fit(samples);

        var ex = Assert.Throws<InvalidOperationException>(() => ChiSquareTest.Run(samples, fitted, 0.05));
        Assert.Contains("degrees of freedom", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Run_RejectsNullEmptyAndNonFiniteInputs()
    {
        var samples = ExponentialSamples(0.5, seed: 4, count: 30);
        var fitted = new ExponentialFitter().Fit(samples);

        Assert.Throws<ArgumentNullException>(() => ChiSquareTest.Run(null!, fitted, 0.05));
        Assert.Throws<ArgumentNullException>(() => ChiSquareTest.Run(samples, null!, 0.05));
        Assert.Throws<ArgumentException>(() => ChiSquareTest.Run(Array.Empty<double>(), fitted, 0.05));
        Assert.Throws<ArgumentException>(() => ChiSquareTest.Run(new[] { 1.0, double.NaN }, fitted, 0.05));
        Assert.Throws<ArgumentException>(() => ChiSquareTest.Run(new[] { 1.0, double.PositiveInfinity }, fitted, 0.05));

        foreach (double alpha in new[] { 0.0, 1.0, -0.1, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentException>(() => ChiSquareTest.Run(samples, fitted, alpha));
        }
    }

    [Fact]
    public void Run_UnusableQuantilesSurfaceAsInvalidOperation()
    {
        var samples = ExponentialSamples(0.5, seed: 4, count: 30);
        var fitted = CustomFit(p => p, _ => double.NaN);

        Assert.Throws<InvalidOperationException>(() => ChiSquareTest.Run(samples, fitted, 0.05));
    }

    [Fact]
    public void UniformData_FittedToExponential_IsRejected()
    {
        // Uniform data is dramatically non-exponential: the statistic is huge and
        // the test must say so rather than report an "acceptable" fit.
        var samples = new ContinuousUniform(0.0, 10.0) { RandomSource = new MersenneTwister(11) }
            .Samples()
            .Take(500)
            .ToArray();
        var fitted = new ExponentialFitter().Fit(samples); // mean 5 ⇒ rate 0.2 — a bad fit

        var result = ChiSquareTest.Run(samples, fitted, 0.05);

        Assert.True(result.RejectFit);
        Assert.True(result.Statistic > 20);
    }

    [Fact]
    public void Run_MultiSeedCalibration_RejectsNearTheConfiguredRate()
    {
        // Under the null (data from the fitted family) a 5 % test should reject about
        // 5 % of the time. 50 deterministic seeds give a stable calibration check:
        // the full-support bins and CDF expected counts must not inflate rejections.
        int rejections = 0;
        for (int seed = 1; seed <= 50; seed++)
        {
            var samples = ExponentialSamples(0.5, seed, count: 500);
            var fitted = new ExponentialFitter().Fit(samples);
            var result = ChiSquareTest.Run(samples, fitted, 0.05);

            Assert.Equal(20, result.Observed.Count);
            Assert.Equal(18, result.DegreesOfFreedom);
            Assert.InRange(result.PValue, 0.0, 1.0);
            Assert.True(double.IsFinite(result.Statistic) && result.Statistic >= 0);
            Assert.Equal(samples.Length, result.Observed.Sum());
            Assert.Equal(samples.Length, result.Expected.Sum(), 8);
            if (result.RejectFit)
            {
                rejections++;
            }
        }

        Assert.InRange(rejections, 0, 8);
    }

    [Fact]
    public void Decision_UsesRejectAndFailToRejectWording()
    {
        var samples = ExponentialSamples(0.5, seed: 6, count: 500);
        var fitted = new ExponentialFitter().Fit(samples);
        var result = ChiSquareTest.Run(samples, fitted, 0.05);

        Assert.Equal(result.RejectFit ? "Reject" : "Fail to reject", result.Decision);
        Assert.Contains(result.Decision, new[] { "Reject", "Fail to reject" });
    }
}
