namespace OpdSimulator.Data.Fitting;

using MathNet.Numerics;

/// <summary>
/// Runs the Pearson chi-square goodness-of-fit test with equal-probability bins (FR-STAT-3/4).
/// </summary>
/// <remarks>
/// <para>
/// Procedure: choose k bins (square-root rule, clamped, and never more than n/5 so the
/// average bin expects at least five observations), place interior edges at the fitted
/// distribution's quantiles with open tails at ±∞, count observations against the
/// fitted CDF, compute the statistic, then get the p-value from the χ² distribution
/// with k − 1 − p degrees of freedom (p = number of estimated parameters). This is
/// the textbook analysis the viva expects; MathNet's
/// <see cref="MathNet.Numerics.Distributions.ChiSquared"/> supplies the distribution,
/// while the test itself is computed here (D-040, D-044).
/// </para>
/// <para>
/// Expected counts come from the actual fitted CDF mass of each bin,
/// <c>Eᵢ = n·(F(upperᵢ) − F(lowerᵢ))</c>, never a hard-coded n/k — the two agree only
/// when every bin really carries probability 1/k.
/// </para>
/// <para>
/// Guard: the classical rule <c>Eᵢ ≥ 5</c> is required, otherwise the χ²
/// approximation is unreliable and the test must not print a number pretending
/// otherwise (fail loud).
/// </para>
/// </remarks>
public static class ChiSquareTest
{
    /// <summary>Minimum expected count per bin for a trustworthy χ² approximation.</summary>
    private const double MinimumExpectedCount = 5.0;

    /// <summary>Floating-point tolerance on the expected-count guard only; it never moves a bin edge.</summary>
    private const double ExpectedTolerance = 1e-8;

    /// <summary>
    /// Performs the test for one sample and fitted distribution.
    /// </summary>
    /// <param name="samples">The observed continuous sample; all values must be finite.</param>
    /// <param name="fitted">The fitted distribution to test against.</param>
    /// <param name="alpha">Significance level, strictly between 0 and 1.</param>
    /// <returns>The full test result with bins, statistic, p-value and decision.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="samples"/> or <paramref name="fitted"/> is null.</exception>
    /// <exception cref="ArgumentException">If the sample is empty, contains a non-finite value, or alpha is outside (0,1).</exception>
    /// <exception cref="InvalidOperationException">
    /// If there are too few observations for a valid chi-square test (df &lt; 1), an
    /// expected bin count is below 5, or the fitted quantiles are unusable.
    /// </exception>
    public static ChiSquareResult Run(IReadOnlyList<double> samples, FittedDistribution fitted, double alpha)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(fitted);

        if (samples.Count == 0)
            throw new ArgumentException("Samples cannot be empty.", nameof(samples));

        if (samples.Any(x => !double.IsFinite(x)))
            throw new ArgumentException("Samples must be finite.", nameof(samples));

        if (!double.IsFinite(alpha) || alpha <= 0 || alpha >= 1)
            throw new ArgumentException("Alpha must be strictly between 0 and 1.", nameof(alpha));

        int parameterCount = fitted.Parameters.Count;

        // The n/5 ceiling targets at least five expected observations per bin; df is
        // checked before any edges are built so an impossible test fails with one clear
        // message instead of a misleading p-value.
        int bins = Math.Min(BinSelector.BinCount(samples.Count), samples.Count / 5);
        int df = bins - 1 - parameterCount;
        if (df < 1)
        {
            throw new InvalidOperationException(
                $"Not enough observations for chi-square testing: {samples.Count} samples give " +
                $"{bins} bin(s), and {bins} − 1 − {parameterCount} fitted parameters = {df} degrees of freedom.");
        }

        double[] edges = BinSelector.EqualProbabilityEdges(bins, samples, fitted.InverseCdf);
        int[] observed = BinSelector.ObservedFrequencies(samples, edges);

        var expected = new double[bins];
        double statistic = 0;
        for (int i = 0; i < bins; i++)
        {
            // The open outer tails keep the model's full support: bin 0 starts at -∞
            // (lower probability 0) and the last bin ends at +∞ (upper probability 1).
            double lowerProbability = i == 0 ? 0.0 : fitted.Cdf(edges[i]);
            double upperProbability = i == bins - 1 ? 1.0 : fitted.Cdf(edges[i + 1]);

            expected[i] = samples.Count * (upperProbability - lowerProbability);
            if (!double.IsFinite(expected[i]) || expected[i] < MinimumExpectedCount - ExpectedTolerance)
            {
                throw new InvalidOperationException(
                    $"Expected counts too small for a reliable chi-square test: bin {i + 1} expects " +
                    $"{expected[i]:0.####} observations (minimum {MinimumExpectedCount:0}).");
            }

            double difference = observed[i] - expected[i];
            statistic += (difference * difference) / expected[i];
        }

        // Stable upper-tail probability. 1 - CDF cancels catastrophically when the
        // statistic is large and the p-value is very small; GammaUpperRegularized is
        // the same survival function evaluated without that subtraction.
        double pValue = SpecialFunctions.GammaUpperRegularized(df / 2.0, statistic / 2.0);

        return new ChiSquareResult(
            Statistic: statistic,
            DegreesOfFreedom: df,
            PValue: pValue,
            Alpha: alpha,
            RejectFit: pValue < alpha,
            Observed: observed,
            Expected: expected.ToList(),
            BinEdges: edges);
    }
}
