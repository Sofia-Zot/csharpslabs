using System.Collections.Generic;

namespace SkipMaster.Domain;

/// <summary>
/// Незавершённый прогон клиента лабы 5 - прогресс и исходы последнего прожитого дня для сидирования Истории.
/// </summary>
public sealed record StudentRun(
    int Id,
    int CurrentDay,
    int TotalPleasure,
    IReadOnlyList<RunOutcome> LastDayOutcomes);
