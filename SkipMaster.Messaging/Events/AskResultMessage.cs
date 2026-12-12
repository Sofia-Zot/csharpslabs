using SkipMaster.Domain;

namespace SkipMaster.Messaging.Events;

/// <summary>
/// Исход опроса одной пары - публикуется Сервисом Преподавателя, забирается Сервисом Истории.
/// </summary>
public sealed record AskResultMessage(Subject Subject, int Day, bool Asked);
