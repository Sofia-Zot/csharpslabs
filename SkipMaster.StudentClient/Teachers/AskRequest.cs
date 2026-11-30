namespace SkipMaster.StudentClient.Teachers;

/// <summary>
/// Запрос преподавателю - день и пришёл ли студент.
/// </summary>
public sealed record AskRequest(int Day, bool Attended);
