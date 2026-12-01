namespace SkipMaster.StudentClient.Teachers;

/// <summary>
/// Ответ преподавателя - спросил или нет.
/// </summary>
public sealed record AskResponse(int Day, string Subject, bool Asked);
