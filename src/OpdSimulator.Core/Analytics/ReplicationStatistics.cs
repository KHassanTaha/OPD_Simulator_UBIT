namespace OpdSimulator.Core.Analytics;

using MathNet.Numerics.Distributions;

/// <summary>
/// Descriptive statistics and a two-sided confidence interval for the mean of
/// independent replication results (FR-VAL-5).
/// </summary>
/// <param name="Count">Number of replications in the sample.</param>
/// <param name="Mean">Sample mean of the replicated values.</param>
/// <param name="SampleStandardDeviation">Unbiased sample standard deviation (n − 1 denominator).</param>
/// <param name="StandardError">Standard error of the mean, <c>s / √n</c>.</param>
/// <param name="ConfidenceLevel">Requested confidence level, between 0 and 1 exclusive (e.g. 0.95).</param>
/// <param name="CriticalValue">
/// Two-sided Student-t critical value used for the interval, or <c>null</c>
/// when <paramref name="Count"/> is 1 (no interval can be formed).
/// </param>
/// <param name="HalfWidth">Half-width of the interval (<c>t · SE</c>), or <c>null</c> when <paramref name="Count"/> is 1.</param>
/// <param name="Lower">Lower confidence bound (<c>Mean − HalfWidth</c>), or <c>null</c> when <paramref name="Count"/> is 1.</param>
/// <param name="Upper">Upper confidence bound (<c>Mean + HalfWidth</c>), or <c>null</c> when <paramref name="Count"/> is 1.</param>
public sealed record ReplicationSummary(
    int Count,
    double Mean,
    double SampleStandardDeviation,
    double StandardError,
    double ConfidenceLevel,
    double? CriticalValue,
    double? HalfWidth,
    double? Lower,
    double? Upper);

/// <summary>
/// Summarises independent replications into a mean and a Student-t confidence
/// interval for that mean (FR-VAL-5).
/// </summary>
/// <remarks>
/// <para>
/// The interval uses the sample standard deviation with an <c>n − 1</c>
/// denominator and the Student-t critical value with <c>n − 1</c> degrees of
/// freedom. That is the standard small-sample form: using 1.96 would understate
/// the uncertainty when only a handful of replications are run, and using the
/// population denominator would make the interval narrower than the evidence
/// justifies. One replication yields a point estimate only, never an interval.
/// </para>
/// </remarks>
public static class ReplicationStatistics
{
    /// <summary>
    /// Computes the sample mean, standard deviation, standard error and
    /// two-sided confidence interval for a list of replication values.
    /// </summary>
    /// <param name="samples">The per-replication metric values (one per replication).</param>
    /// <param name="confidenceLevel">Confidence level in (0, 1); defaults to 0.95.</param>
    /// <returns>The summary; interval fields are <c>null</c> when only one value is supplied.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="samples"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="samples"/> is empty or contains a value that is not finite.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="confidenceLevel"/> is NaN or not strictly between 0 and 1.
    /// </exception>
    public static ReplicationSummary Summarise(
        IReadOnlyList<double> samples,
        double confidenceLevel = 0.95)
    {
        if (samples is null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (double.IsNaN(confidenceLevel) || confidenceLevel <= 0.0 || confidenceLevel >= 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(confidenceLevel),
                confidenceLevel,
                "Confidence level must be strictly between 0 and 1 (e.g. 0.95).");
        }

        if (samples.Count == 0)
        {
            throw new ArgumentException("At least one replication value is required.", nameof(samples));
        }

        double sum = 0.0;
        for (int i = 0; i < samples.Count; i++)
        {
            double value = samples[i];
            if (!double.IsFinite(value))
            {
                throw new ArgumentException(
                    $"Replication value {i + 1} is not finite ({value}); a non-finite metric cannot be summarised.",
                    nameof(samples));
            }

            sum += value;
        }

        int count = samples.Count;
        double mean = count == 1 ? samples[0] : sum / count;
        if (count == 1)
        {
            return new ReplicationSummary(count, mean, 0.0, 0.0, confidenceLevel, null, null, null, null);
        }

        double squaredDeviations = 0.0;
        for (int i = 0; i < count; i++)
        {
            double deviation = samples[i] - mean;
            squaredDeviations += deviation * deviation;
        }

        double standardDeviation = Math.Sqrt(squaredDeviations / (count - 1));
        double standardError = standardDeviation / Math.Sqrt(count);
        double upperTail = 1.0 - (1.0 - confidenceLevel) / 2.0;
        double critical = StudentT.InvCDF(0.0, 1.0, count - 1, upperTail);
        double halfWidth = critical * standardError;

        return new ReplicationSummary(
            count,
            mean,
            standardDeviation,
            standardError,
            confidenceLevel,
            critical,
            halfWidth,
            mean - halfWidth,
            mean + halfWidth);
    }
}
