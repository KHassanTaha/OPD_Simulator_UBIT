namespace OpdSimulator.Data.Tests;

using OpdSimulator.Core.Distributions;
using OpdSimulator.Data.Fitting;

/// <summary>
/// Guards the log-likelihood repair in <see cref="GammaFitter"/>.
/// </summary>
/// <remarks>
/// Zero durations can lead to infinite density at the origin.
/// </para>
/// </remarks>
public class GammaFitterTests
{
    /// <summary>
    /// A sample shaped like the real one: mostly short services with a few zeros in
    /// it, which is what makes the moment-matched shape fall below 1 and the density
    /// diverge at the origin. 60 points, matching samples/sample_patients.csv.
    /// </summary>
    private static List<double> SampleWithZeros(int count, int zeros)
    {
        var values = new List<double>();
        for (int i = 0; i < count - zeros; i++)
        {
            values.Add(1.0 + (i % 5));
        }

        for (int i = 0; i < zeros; i++)
        {
            values.Add(0.0);
        }

        return values;
    }

    [Fact]
    public void GammaFitter_LogLikelihood_IsFinite_ForSampleContainingZeros()
    {
        var samples = SampleWithZeros(60, 8);

        var fit = new GammaFitter().Fit(samples);

        Assert.True(
            double.IsFinite(fit.LogLikelihood),
            $"Log-likelihood must be finite; was {fit.LogLikelihood}. A non-finite value is the bug this test guards.");
    }

    [Fact]
    public void GeneralFitter_FiniteLikelihood_WhenSampleContainsZeros()
    {
        var samples = SampleWithZeros(60, 8);

        var result = GeneralDistributionFitter.FitBest(samples);

        var accepted = result.AllCandidates.Where(c => !c.Rejected).ToList();
        Assert.NotEmpty(accepted);
        Assert.All(accepted, c => Assert.True(double.IsFinite(c.LogLikelihood)));
    }

    [Fact]
    public void GammaFitter_PreservesZeroSamplesForChiSquare()
    {
        var samples = SampleWithZeros(60, 8);

        var gamma = new GammaFitter().Fit(samples);

        Assert.Equal(samples.Count, gamma.SampleSize);
        Assert.Equal(samples.Count, ChiSquareTest.Run(samples, gamma, 0.05).Observed.Sum());
    }

    [Fact]
    public void GammaFitter_ExcludesZerosFromLikelihood_ButKeepsFullSampleForMomentMatch()
    {
        // The repair is deliberately narrow: the moment estimate is still taken from
        // every sample, and only the corrupted log-likelihood sum drops the zeros. If a
        // future edit "helpfully" switches the moment match to the positive subset
        // instead, the parameters would change and this test fails.
        var samples = SampleWithZeros(60, 8);

        var fit = new GammaFitter().Fit(samples);

        var mean = samples.Average();
        var variance = samples.Sum(s => (s - mean) * (s - mean)) / samples.Count;
        var expectedShape = (mean * mean) / variance;

        Assert.Equal(60, fit.SampleSize); // every sample still counts toward the moment match.
        Assert.Equal(expectedShape, fit.Parameters["shape"], 12);
    }

    [Fact]
    public void GammaFitter_TooFewPositiveSamples_RejectsWithNamedReason()
    {
        // 20 zeros among 40 samples: 20 positive survive, which is exactly the
        // threshold, so the fit proceeds. One more zero must cross it and be refused
        // with the reason string the search reports to the user.
        var atThreshold = SampleWithZeros(40, 20);
        var fit = new GammaFitter().Fit(atThreshold);
        Assert.True(double.IsFinite(fit.LogLikelihood));

        var belowThreshold = SampleWithZeros(40, 21);
        var error = Assert.Throws<ArgumentException>(() => new GammaFitter().Fit(belowThreshold));
        Assert.Equal("Not enough positive samples (need ≥ 20, have 19).", error.Message);
    }

    [Fact]
    public void GeneralFitter_ReportsNotEnoughPositiveSamples_AsTheRejectionReason()
    {
        // The reason must reach the user through the family search, not just the
        // exception, because the auto-fit badge shows this text verbatim.
        var samples = SampleWithZeros(40, 21);

        var result = GeneralDistributionFitter.FitBest(samples);

        var gamma = result.AllCandidates.Single(c => c.Family == DistributionFamily.Gamma);
        Assert.True(gamma.Rejected);
        Assert.Equal("Not enough positive samples (need ≥ 20, have 19).", gamma.RejectionReason);
    }

    [Fact]
    public void GammaFitter_AllPositiveSample_IsUnchangedByTheRepair()
    {
        // Guard against over-correction: with no zeros to exclude, the fit must be
        // bit-identical to what it produced before the repair, so no previously
        // correct Gamma fit moves.
        var samples = Enumerable.Range(1, 40).Select(i => 1.0 + (i % 7)).ToList();

        var fit = new GammaFitter().Fit(samples);

        Assert.Equal(40, fit.SampleSize);
        Assert.True(double.IsFinite(fit.LogLikelihood));

        // Recomputing the naive all-samples sum must give the same answer, since the
        // exclusion removed nothing.
        var mean = samples.Average();
        var variance = samples.Sum(s => (s - mean) * (s - mean)) / samples.Count;
        var expected = new MathNet.Numerics.Distributions.Gamma(
            (mean * mean) / variance, mean / variance);
        var naive = samples.Sum(x => Math.Log(expected.Density(x)));
        Assert.Equal(naive, fit.LogLikelihood, 10);
    }
}
