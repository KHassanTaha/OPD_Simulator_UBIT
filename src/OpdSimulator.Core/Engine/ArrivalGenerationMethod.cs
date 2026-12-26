namespace OpdSimulator.Core.Engine;

/// <summary>
/// How the engine generates the external patient arrival stream.
/// </summary>
public enum ArrivalGenerationMethod
{
    /// <summary>
    /// Existing behaviour: a continuous Poisson arrival stream sampled from
    /// exponential inter-arrival times (or the configured arrival family).
    /// </summary>
    Exponential = 0,

    /// <summary>
    /// Poisson cumulative-probability patient limit with stochastic timings:
    /// the Poisson CDF table fixes a finite patient count and the engine drains
    /// that batch without a fixed horizon.
    /// </summary>
    CpPatientLimit = 1,
}
