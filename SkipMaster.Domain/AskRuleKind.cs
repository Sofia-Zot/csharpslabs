namespace SkipMaster.Domain;

/// <summary>
/// Тип правила опроса - номера совпадают со значением RuleType в базе.
/// </summary>
public enum AskRuleKind
{
    Random = 1,
    DependOnSubject = 2,
    XorSubjects = 3,
}
