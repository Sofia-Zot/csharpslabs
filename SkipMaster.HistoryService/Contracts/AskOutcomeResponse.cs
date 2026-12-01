namespace SkipMaster.HistoryService.Contracts;

/// <summary>
/// Исход опроса за день по предмету - null, если записи нет (день ещё не прошёл).
/// </summary>
public sealed record AskOutcomeResponse(int Day, string Subject, bool? Asked);
