namespace SkipMaster.Domain;

/// <summary>
/// Тип правила опроса - номера совпадают со значением RuleType в базе.
/// </summary>
public enum AskRuleKind
{
    Random,
    DependOnSubject,
    XorSubjects,
}
