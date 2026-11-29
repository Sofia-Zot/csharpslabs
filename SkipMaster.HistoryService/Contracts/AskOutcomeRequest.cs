namespace SkipMaster.HistoryService.Contracts;

/// <summary>
/// Запись исхода опроса - преподаватель сообщает, спросил ли он пришедшего студента.
/// </summary>
public sealed record AskOutcomeRequest(int Day, string Subject, bool Asked);
