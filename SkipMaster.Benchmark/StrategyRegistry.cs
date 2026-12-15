using SkipMaster.Strategies;

namespace SkipMaster.Benchmark;

/// <summary>
/// Встроенные кандидаты серии. Для конкурсных прогонов сюда добавляется F2a.
/// </summary>
public static class StrategyRegistry
{
    public static IReadOnlyList<BatchCandidate> Defaults()
    {
        return new[]
        {
            new BatchCandidate("always-attend", () => new AlwaysAttend()),
            new BatchCandidate("last-outcome", () => new LastOutcomeStrategy()),
            new BatchCandidate("f2a", () => new BayesTerminalStrategy()),
        };
    }
}
