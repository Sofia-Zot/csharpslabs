namespace SkipMaster.HistoryService.Contracts;

/// <summary>
/// Тело ошибки - понятное сообщение вместо stack trace.
/// </summary>
public sealed record ErrorResponse(string Error);
