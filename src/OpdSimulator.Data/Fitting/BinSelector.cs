namespace OpdSimulator.Data.Fitting;

/// <summary>
/// Chooses bin counts and equal-probability bin edges for the chi-square test (FR-STAT-3).
/// </summary>
/// <remarks>
/// Two DFT-standard design rules, both easy to defend in the viva:
/// <list type="bullet">
/// <item><b>Bin count</b> follows the square-root rule <c>k = ceil(√n)</c>, clamped to
/// [5,20] so very small samples still give a usable test and very large samples do
/// not explode the report. <see cref="ChiSquareTest"/> may reduce <c>k</c> further so
/// every bin expects at least five observations.</item>
/// <item><b>Edges</b> are equal-probability: interior cut-points are the fitted
/// distribution's quantiles at i/k, so every bin is expected to hold n/k observations.
/// The outer edges are open tails (<c>−∞</c> and <c>+∞</c>), preserving the model's
/// full support rather than trimming it to the observed sample min/max. The outer
/// edges are interval limits, never generated values.</item>
/// </list>
/// </remarks>
public static class BinSelector
{
    /// <summary>
    /// Computes the number of bins for a sample of the given size.
    /// </summary>
    /// <param name="sampleSize">Number of observations.</param>
    /// <returns>ceil(√n) clamped to [5, 20].</returns>
    public static int BinCount(int sampleSize)
        => Math.Clamp((int)Math.Ceiling(Math.Sqrt(sampleSize)), 5, 20);

    /// <summary>
    /// Computes k+1 equal-probability bin edges from the fitted distribution.
    /// </summary>
    /// <param name="binCount">Number of bins (at least 2).</param>
    /// <param name="samples">The observed sample; all values must be finite.</param>
    /// <param name="inverseCdf">Quantile function of the fitted distribution (defines the interior edges).</param>
    /// <returns>
    /// Edges array of length <paramref name="binCount"/> + 1. The first edge is
    /// <see cref="double.NegativeInfinity"/>, the last is
    /// <see cref="double.PositiveInfinity"/>, and the interior edges are finite and
    /// strictly increasing.
    /// </returns>
    /// <exception cref="ArgumentNullException">If <paramref name="samples"/> or <paramref name="inverseCdf"/> is null.</exception>
    /// <exception cref="ArgumentException">If <paramref name="samples"/> is empty or contains a non-finite value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="binCount"/> is less than 2.</exception>
    /// <exception cref="InvalidOperationException">
    /// If the fitted quantile function returns a non-finite or non-increasing interior edge.
    /// </exception>
    public static double[] EqualProbabilityEdges(int binCount, IReadOnlyList<double> samples, Func<double, double> inverseCdf)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(inverseCdf);

        if (samples.Count == 0)
            throw new ArgumentException("Samples cannot be empty.", nameof(samples));

        if (samples.Any(x => !double.IsFinite(x)))
            throw new ArgumentException("Samples must be finite.", nameof(samples));

        if (binCount < 2)
            throw new ArgumentOutOfRangeException(nameof(binCount), binCount, "At least two bins are required.");

        var edges = new double[binCount + 1];
        edges[0] = double.NegativeInfinity;
        edges[binCount] = double.PositiveInfinity;

        for (int i = 1; i < binCount; i++)
        {
            double edge = inverseCdf((double)i / binCount);

            // No epsilon jitter: inventing boundaries would create near-zero-width bins
            // whose CDF mass is nothing like the n/k the old expected count assumed.
            if (!double.IsFinite(edge) || edge <= edges[i - 1])
            {
                throw new InvalidOperationException(
                    $"Cannot construct distinct quantile boundaries: interior edge {i} is {edge} " +
                    $"after {edges[i - 1]}.");
            }

            edges[i] = edge;
        }

        return edges;
    }

    /// <summary>
    /// Counts how many <paramref name="samples"/> fall into each bin defined by <paramref name="edges"/>.
    /// </summary>
    /// <remarks>
    /// Boundary convention: each bin is <c>(lower, upper]</c>. The first bin is
    /// <c>(-∞, e₁]</c> and the last is <c>(eₖ₋₁, +∞)</c>, so every finite observation
    /// falls in exactly one bin.
    /// </remarks>
    /// <param name="samples">Observations, all finite.</param>
    /// <param name="edges">Length-k+1 strictly increasing bin edges.</param>
    /// <returns>k observed frequencies.</returns>
    public static int[] ObservedFrequencies(IReadOnlyList<double> samples, IReadOnlyList<double> edges)
    {
        var counts = new int[edges.Count - 1];
        foreach (double x in samples)
        {
            // Find the first bin whose upper edge is >= x: (lower, upper].
            int bin = -1;
            for (int i = 1; i < edges.Count; i++)
            {
                if (x <= edges[i])
                {
                    bin = i - 1;
                    break;
                }
            }
            if (bin < 0)
                bin = counts.Length - 1; // exact maximum value beyond the last finite edge
            counts[bin]++;
        }
        return counts;
    }
}
