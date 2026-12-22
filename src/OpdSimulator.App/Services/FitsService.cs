namespace OpdSimulator.App.Services;

using OpdSimulator.App.Models;
using OpdSimulator.Data.Fitting;

/// <summary>
/// Fits a distribution family to a sample series and runs the chi-square
/// goodness-of-fit, producing the <see cref="FitReport"/> rows shown in the
/// results panel (FR-STAT-8). A failed fit yields a report with null results so
/// callers render a clean "fit unavailable" line instead of crashing. A fit
/// that succeeded but whose chi-square test is unavailable keeps the fitted
/// distribution and records the reason in <see cref="FitReport.Note"/>.
/// </summary>
public static class FitsService
{
    /// <summary>Significance level used when the caller does not supply one (5%).</summary>
    public const double DefaultAlpha = 0.05;

    /// <summary>
    /// Fits <paramref name="familyName"/> to <paramref name="samples"/> and
    /// tests the result at the given significance level (5d.2, D-113).
    /// </summary>
    public static FitReport Fit(
        string label,
        IReadOnlyList<double> samples,
        string familyName,
        double alpha = DefaultAlpha,
        OpdSimulator.Data.Fitting.FittingTimeUnit unit = OpdSimulator.Data.Fitting.FittingTimeUnit.Minutes)
    {
        if (samples.Count == 0)
        {
            return new FitReport(label, samples, null, null, unit);
        }

        if (!DistributionFitterFactory.TryCreate(familyName, out var fitter))
        {
            return new FitReport(label, samples, null, null, unit);
        }

        FittedDistribution fitted;
        try
        {
            fitted = fitter!.Fit(samples);
        }
        catch (Exception)
        {
            // Degenerate samples (e.g. all-zero service times) are legitimate
            // GUI input; surface a null report rather than an exception.
            return new FitReport(label, samples, null, null, unit);
        }

        try
        {
            var chiSquare = ChiSquareTest.Run(samples, fitted, alpha);
            return new FitReport(label, samples, fitted, chiSquare, unit);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // The fit itself is valid; only the goodness-of-fit test is unavailable
            // (too few observations for a valid bin count/df, or unusable quantiles).
            // Keep the fit and state the reason rather than discarding both.
            return new FitReport(label, samples, fitted, null, unit, $"chi-square unavailable: {ex.Message}");
        }
    }
}
