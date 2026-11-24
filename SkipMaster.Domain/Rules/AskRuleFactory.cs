using System;

namespace SkipMaster.Domain.Rules;

/// <summary>
/// Собирает правило обратно из сохраненных параметров при продолжении сессии.
/// </summary>
public static class AskRuleFactory
{
    public static IAskRule Create(AskRuleDescription description)
    {
        return description.Kind switch
        {
            AskRuleKind.Random => new RandomAskRule(),
            AskRuleKind.DependOnSubject => new DependOnSubjectRule(Required(description.SubjectA, description)),
            AskRuleKind.XorSubjects => new XorSubjectsRule(
                Required(description.SubjectA, description),
                Required(description.SubjectB, description)),
            _ => throw new ArgumentException($"Неизвестный тип правила: {description.Kind}", nameof(description)),
        };
    }

    private static Subject Required(Subject? subject, AskRuleDescription description)
    {
        return subject ?? throw new ArgumentException(
            $"Для правила {description.Kind} не задан предмет",
            nameof(description));
    }
}
