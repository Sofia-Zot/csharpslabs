namespace SkipMaster.TeacherService.Contracts;

/// <summary>
/// Запрос студента - какой день и пришёл ли он на пару.
/// </summary>
public sealed record AskRequest(int Day, bool Attended);
