namespace SkipMaster.TeacherService.Contracts;

/// <summary>
/// Ответ преподавателя - спросил ли он студента в этот день.
/// </summary>
public sealed record AskResponse(int Day, string Subject, bool Asked);
