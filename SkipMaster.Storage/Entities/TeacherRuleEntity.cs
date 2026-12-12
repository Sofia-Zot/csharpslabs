using SkipMaster.Domain;

namespace SkipMaster.Storage.Entities;

/// <summary>
/// Параметры правила одного преподавателя внутри сессии (тип правила, предметы А и Б).
/// </summary>
/// <remarks>RuleType хранит числовое значение <see cref="AskRuleKind"/>.</remarks>
public sealed class TeacherRuleEntity
{
    public int Id { get; set; }

    public int SessionId { get; set; }

    public Subject Subject { get; set; }

    public int RuleType { get; set; }

    public Subject? SubjectA { get; set; }

    public Subject? SubjectB { get; set; }

    public SemesterSessionEntity Session { get; set; } = null!;
}
