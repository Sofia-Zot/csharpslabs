using System;
using System.Collections.Generic;

namespace SkipMaster.Domain.Rules;

/// <summary>
/// Спросить случайно с вероятностью 50 %.
/// </summary>
public sealed class RandomAskRule : IAskRule
{
    private const double AskProbability = 0.5;

    public IReadOnlyList<Subject> WatchedSubjects => Array.Empty<Subject>();

    public bool ShouldAsk(YesterdayInfo yesterday, IRandomSource random)
    {
        return random.NextDouble() < AskProbability;
    }

    public AskRuleDescription Describe()
    {
        return new AskRuleDescription(default, AskRuleKind.Random);
    }
}
