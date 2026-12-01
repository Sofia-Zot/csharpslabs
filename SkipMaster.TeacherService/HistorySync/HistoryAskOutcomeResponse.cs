namespace SkipMaster.TeacherService.HistorySync;

/// <summary>
/// Исход опроса, как его отдает Сервис Истории - asked null, если записи нет.
/// </summary>
public sealed record HistoryAskOutcomeResponse(int Day, string Subject, bool? Asked);
