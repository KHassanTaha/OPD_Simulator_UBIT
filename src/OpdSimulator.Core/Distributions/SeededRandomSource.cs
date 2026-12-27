namespace OpdSimulator.Core.Distributions;

/// <summary>
/// A seeded <see cref="System.Random"/>-backed implementation of <see cref="IRandomSource"/>.
/// </summary>
/// <remarks>
/// Wraps <see cref="System.Random"/> so that the same seed always reproduces the
/// same sequence (PRD FR-VAL-3). .NET 8's <see cref="System.Random"/>
/// is deterministic per-process/per-runtime-version; pinning the runtime via
/// <c>global.json</c> keeps sequences stable across machines.
/// </remarks>
public sealed class SeededRandomSource : IRandomSource
{
    /// <summary>Resolve automatic mode once at the start of a run.</summary>
    public static int NewSeed() => Random.Shared.Next(100000, 1000000);

    private Random _random;

    public SeededRandomSource(int? seed = null)
    {
        _random = new Random(seed ?? NewSeed());
    }

    /// <inheritdoc />
    public void SetSeed(int seed)
    {
        _random = new Random(seed);
    }

    /// <inheritdoc />
    public double NextDouble() => _random.NextDouble();
}
