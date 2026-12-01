namespace SkipMaster.TeacherService.Contracts;

/// <summary>
/// Тело ошибки - понятное сообщение вместо stack trace.
/// </summary>
public sealed record AskErrorResponse(string Error);
