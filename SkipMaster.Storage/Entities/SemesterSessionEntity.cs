using System.Collections.Generic;
using SkipMaster.Domain;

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

    // кто спрашивал и кто посещал вчера - json-строка, ключи - предметы
    public Dictionary<Subject, bool> YesterdayAsked { get; set; } = new();

    public Dictionary<Subject, bool> YesterdayAttended { get; set; } = new();

    public List<TeacherRuleEntity> TeacherRules { get; } = new();
}
