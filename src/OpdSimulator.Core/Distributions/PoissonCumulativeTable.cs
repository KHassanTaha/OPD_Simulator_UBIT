namespace OpdSimulator.Core.Distributions;

using System.Globalization;

/// <summary>
/// One row of a Poisson cumulative-probability table.
/// </summary>
/// <param name="X">The count of arrivals in the interval.</param>
/// <param name="Probability">Full-precision P(X = x).</param>
/// <param name="CumulativeProbability">Full-precision cumulative probability CP(x) = P(X ≤ x), never above 1.</param>
public sealed record PoissonCumulativeRow(int X, double Probability, double CumulativeProbability)
{
    /// <summary>Number of decimal places used only for the displayed cumulative probability.</summary>
    public const int DisplayDecimals = PoissonCumulativeTable.DisplayDecimals;

    /// <summary>
    /// Cumulative probability rounded to 9 decimal places for display only.
    /// </summary>
    public double RoundedCumulativeProbability =>
        Math.Min(1.0, Math.Round(CumulativeProbability, DisplayDecimals, MidpointRounding.AwayFromZero));

    /// <summary>Display form of <see cref="CumulativeProbability"/>, rounded to 9 decimals and clamped to 1.</summary>
    public string CumulativeProbability9 =>
        RoundedCumulativeProbability.ToString("F9", CultureInfo.InvariantCulture);

    /// <summary>Display form of <see cref="Probability"/>, rounded to 9 decimals.</summary>
    public string Probability9 =>
        Math.Min(1.0, Probability).ToString("F9", CultureInfo.InvariantCulture);
}

/// <summary>
/// Poisson cumulative-probability table used by the CP-based patient-limit
/// arrival generation method.
/// </summary>
/// <remarks>
/// <para>
/// Computed by the stable recurrence <c>p(0) = e^(-λ)</c> and
/// <c>p(x) = p(x-1) · λ / x</c>, summing <c>CP(x) = CP(x-1) + p(x)</c> in full
/// double precision. The table stops at the first <c>x</c> whose cumulative
/// probability rounds to <c>1.000000000</c> at 9 decimal places.
/// </para>
/// <para>
/// The cutoff is the patient count: for <c>λ = 2.89</c>, CP(17) rounds to
/// <c>0.999999998</c> and CP(18) rounds to <c>1.000000000</c>, so the cutoff is
/// 18 patients sent to the engine as P0–P17 (last patient index = cutoff − 1).
/// </para>
/// </remarks>
public sealed class PoissonCumulativeTable
{
    /// <summary>Decimal places used for the displayed cumulative probability.</summary>
    public const int DisplayDecimals = 9;

    /// <summary>Hard guard against an unbounded table (λ values that cannot be tabled sensibly).</summary>
    public const int MaxRows = 1_000_000;

    /// <summary>
    /// Largest λ accepted by the recurrence before <c>e^(-λ)</c> underflows in
    /// double precision. Real clinic rates are far below this guard.
    /// </summary>
    public const double MaxSupportedLambda = 700.0;

    /// <summary>Human-readable formula used by the calculations dialog, UI and PDF report.</summary>
    public const string Formula =
        "P(X = x) = e^(-λ) · λ^x / x!  ;  CP(x) = Σ_{k=0..x} P(X = k)";

    private PoissonCumulativeTable(double lambda, IReadOnlyList<PoissonCumulativeRow> rows, int cutoffX)
    {
        Lambda = lambda;
        Rows = rows;
        CutoffX = cutoffX;
    }

    /// <summary>Arrival rate λ used to build the table (patients per minute).</summary>
    public double Lambda { get; }

    /// <summary>All rows from x = 0 through <see cref="CutoffX"/> inclusive.</summary>
    public IReadOnlyList<PoissonCumulativeRow> Rows { get; }

    /// <summary>First x whose cumulative probability rounds to 1.000000000 at 9 decimals.</summary>
    public int CutoffX { get; }

    /// <summary>
    /// The finite patient limit: the last generated patient index, i.e.
    /// <see cref="CutoffX"/> − 1 (17 for λ = 2.89).
    /// </summary>
    public int PatientLimit => CutoffX - 1;

    /// <summary>
    /// Number of patients generated, P0 through P<see cref="PatientLimit"/>
    /// inclusive (18 for λ = 2.89).
    /// </summary>
    public int GeneratedPatientCount => CutoffX;

    /// <summary>The cutoff row (the first row whose displayed CP is 1.000000000).</summary>
    public PoissonCumulativeRow CutoffRow => Rows[^1];

    /// <summary>
    /// Builds the Poisson cumulative-probability table for <paramref name="lambda"/>.
    /// </summary>
    /// <param name="lambda">Arrival rate λ in patients per minute; must be finite and positive.</param>
    /// <returns>The table ending at the first rounded-to-1 cumulative probability.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// If λ is not finite or not positive, is too large for stable Poisson
    /// recurrence, rounds to 1 at x = 0 (no patient can be generated), or does
    /// not reach 1.000000000 within <see cref="MaxRows"/> rows.
    /// </exception>
    public static PoissonCumulativeTable Build(double lambda)
    {
        if (!double.IsFinite(lambda) || lambda <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lambda), lambda,
                "Arrival rate λ must be a finite positive number.");
        }

        if (lambda > MaxSupportedLambda)
        {
            throw new ArgumentOutOfRangeException(nameof(lambda), lambda,
                $"Arrival rate λ is too large for the Poisson cumulative table (maximum supported λ is {MaxSupportedLambda:0}).");
        }

        var rows = new List<PoissonCumulativeRow>();
        double probability = Math.Exp(-lambda);
        double cumulative = 0.0;

        for (int x = 0; x <= MaxRows; x++)
        {
            if (x > 0)
            {
                probability *= lambda / x;
            }

            cumulative += probability;
            if (cumulative > 1.0 || !double.IsFinite(cumulative))
            {
                cumulative = 1.0;
            }

            var row = new PoissonCumulativeRow(x, probability, cumulative);
            rows.Add(row);

            if (row.RoundedCumulativeProbability >= 1.0)
            {
                if (x < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(lambda), lambda,
                        "Arrival rate λ is too small: the Poisson cumulative probability already rounds to 1.000000000 at x = 0, so no patient limit can be derived.");
                }

                return new PoissonCumulativeTable(lambda, rows, x);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(lambda), lambda,
            $"The Poisson cumulative probability did not round to 1.000000000 within {MaxRows} rows.");
    }
}
