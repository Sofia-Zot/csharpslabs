using System.Collections.Generic;

namespace SkipMaster.Storage.Entities;

/// <summary>
/// Сессия симуляции - прогресс студента и сгенерированные правила на момент сохранения.
/// </summary>
public sealed class SemesterSessionEntity
{
    public int Id { get; set; }

    public int CurrentDay { get; set; }

    public int TotalPleasure { get; set; }

    public bool Exploded { get; set; }

    public bool IsFinished { get; set; }

    public List<TeacherRuleEntity> TeacherRules { get; } = new();
}
