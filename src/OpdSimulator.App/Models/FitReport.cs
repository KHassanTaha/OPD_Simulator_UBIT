namespace OpdSimulator.App.Models;

/// <summary>
/// One goodness-of-fit result pair: the <see cref="Fitted"/> distribution a
/// series was fit to plus its <see cref="ChiSquare"/> verdict. The results
/// panel renders these as rows (FR-STAT-8).
/// </summary>
/// <param name="Label">Human label, e.g. "Inter-arrival" or "Reception service".</param>
/// <param name="Samples">The observed series the distribution was fit to.</param>
/// <param name="Fitted">The fitted distribution (null when fitting failed).</param>
/// <param name="ChiSquare">The chi-square verdict, or null when no fit ran or the test is unavailable.</param>
/// <param name="Unit">The unit <paramref name="Samples"/> are expressed in (Phase 8W).</param>
/// <param name="Note">
/// Human explanation when a fit exists but the chi-square test could not be computed
/// (e.g. too few observations for a valid test), or null otherwise.
/// </param>
public sealed record FitReport(
    string Label,
    IReadOnlyList<double> Samples,
    OpdSimulator.Data.Fitting.FittedDistribution? Fitted,
    OpdSimulator.Data.Fitting.ChiSquareResult? ChiSquare,
    OpdSimulator.Data.Fitting.FittingTimeUnit Unit = OpdSimulator.Data.Fitting.FittingTimeUnit.Minutes,
    string? Note = null);