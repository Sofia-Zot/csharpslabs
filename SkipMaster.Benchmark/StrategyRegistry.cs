using SkipMaster.Strategies;

namespace SkipMaster.Benchmark;

/// <summary>
/// Кандидаты конкурсной серии: засчитывается одна стратегия - F2a.
/// Классы AlwaysAttend/LastOutcomeStrategy остаются в проекте: они нужны distributed-режиму лаб.
/// </summary>
public static class StrategyRegistry
{
    public static IReadOnlyList<BatchCandidate> Defaults()
    {
        return new[]
        {
            new BatchCandidate("f2a", () => new BayesTerminalStrategy()),
        };
    }
}
