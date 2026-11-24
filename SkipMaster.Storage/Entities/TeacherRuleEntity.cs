using SkipMaster.Domain;

namespace SkipMaster.Storage.Entities;

/// <summary>
/// Параметры правила одного преподавателя внутри сессии (тип 1-3, предметы А и Б).
/// </summary>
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
