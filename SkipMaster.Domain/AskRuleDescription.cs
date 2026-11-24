namespace SkipMaster.Domain;

/// <summary>
/// Описание правила опроса для сохранения сессии; свой предмет подставляет преподаватель.
/// </summary>
public sealed record AskRuleDescription(
    Subject Subject,
    AskRuleKind Kind,
    Subject? SubjectA = null,
    Subject? SubjectB = null);
