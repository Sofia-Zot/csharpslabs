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

    public IReadOnlyList<AskRuleDescription> Rules { get; init; } = Array.Empty<AskRuleDescription>();
}
