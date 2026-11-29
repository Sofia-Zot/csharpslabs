using System;
using SkipMaster.Domain;

namespace SkipMaster.Simulation;

/// <summary>
/// Обертка над обычным random.
/// </summary>
public sealed class DefaultRandomSource : IRandomSource
{
    private readonly Random _random;

    public DefaultRandomSource(int? seed = null)
    {
        _random = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    public double NextDouble()
    {
        return _random.NextDouble();
    }

    public int Next(int maxExclusive)
    {
        return _random.Next(maxExclusive);
    }
}
