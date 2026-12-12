using System;
using System.Collections.Generic;

namespace SkipMaster.Domain;

/// <summary>
/// Снимок состояния сессии - прогресс студента и правила преподавателей на момент сохранения.
/// </summary>
public sealed class SessionSnapshot
{
    public int CurrentDay { get; init; }

    public int TotalPleasure { get; init; }

    public bool Exploded { get; init; }

    // кто спрашивал вчера - по предмету, порядок в коллекции не важен
    public IReadOnlyDictionary<Subject, bool> YesterdayAsked { get; init; } = new Dictionary<Subject, bool>();

    // кто посещал вчера - по предмету; прогуленные пары студент не наблюдал
    public IReadOnlyDictionary<Subject, bool> YesterdayAttended { get; init; } = new Dictionary<Subject, bool>();

    public IReadOnlyList<AskRuleDescription> Rules { get; init; } = Array.Empty<AskRuleDescription>();
}
