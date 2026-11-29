using System.Collections.Generic;

namespace SkipMaster.Domain;

/// <summary>
/// Три правила = три класса.
/// </summary>
public interface IAskRule
{
    bool ShouldAsk(YesterdayInfo yesterday, IRandomSource random);

    AskRuleDescription Describe();

    // предметы, чьи вчерашние исходы читает правило (у случайного правила список пуст)
    IReadOnlyList<Subject> WatchedSubjects { get; }
}
