namespace SkipMaster.Domain;

/// <summary>
/// Исход опроса по предмету за день прогона - строительный блок «вчера» у преподавателей.
/// </summary>
public sealed record RunOutcome(int Day, Subject Subject, bool Asked);
