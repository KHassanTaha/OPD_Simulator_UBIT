using MathNet.Numerics.Distributions;
using OpdSimulator.Core.Events;
using OpdSimulator.Core.Trace;

namespace OpdSimulator.Core.Engine;

/// <summary>Unrounded Poisson probabilities for the configured one-minute rate.</summary>
public sealed record PoissonRow(int Count, double Probability, double Cumulative);

/// <summary>Actual changes to the future event list, in execution order.</summary>
public sealed record CalendarChange(bool Scheduled, Event Item, int Pending);

/// <summary>Per-run audit of the cutoff, uniform draws and event scheduling.</summary>
public sealed class PoissonLimit
{
    public IReadOnlyList<PoissonRow> Rows { get; }
    public int Count => Rows.Count - 1;
    internal List<UniformDraw> Uniforms { get; } = new();
    internal List<CalendarChange> Changes { get; } = new();
    public IReadOnlyList<UniformDraw> Draws => Uniforms;
    public IReadOnlyList<CalendarChange> Events => Changes;

    public PoissonLimit(double rate)
    {
        if (!double.IsFinite(rate) || rate <= 0 || rate > 10000)
            throw new ArgumentOutOfRangeException(nameof(rate), "CP mode requires 0 < λ ≤ 10,000 per minute for the printable table.");

        var rows = new List<PoissonRow>();
        double cumulative = 0;
        for (int x = 0; ; x++)
        {
            // Log-domain PMF avoids factorial overflow and underflow of the initial mass.
            double probability = Poisson.PMF(rate, x);
            double sum = cumulative + probability;
            // Near the cutoff avoid accumulated rounding error by evaluating the same
            // cumulative sum via the regularized gamma function.
            if (sum > 0.99999)
                sum = Poisson.CDF(rate, x);
            cumulative = Math.Clamp(sum, cumulative, 1);
            rows.Add(new(x, probability, cumulative));
            if (Math.Round(cumulative, 9) == 1)
                break;
        }
        if (rows.Count == 1)
            throw new ArgumentException("CP already rounds to one at zero patients. Increase λ.");
        Rows = rows.AsReadOnly();
    }
}
