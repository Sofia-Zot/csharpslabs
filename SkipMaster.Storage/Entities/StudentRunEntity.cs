using System.Collections.Generic;

namespace SkipMaster.Storage.Entities;

/// <summary>
/// Прогон клиента лабы 5 - прогресс студента по дням, отдельно от сессий лабы 4.
/// </summary>
public sealed class StudentRunEntity
{
    public int Id { get; set; }

    public int CurrentDay { get; set; }

    public int TotalPleasure { get; set; }

    public bool Exploded { get; set; }

    public bool IsFinished { get; set; }

    public List<StudentRunOutcomeEntity> Outcomes { get; } = new();
}
