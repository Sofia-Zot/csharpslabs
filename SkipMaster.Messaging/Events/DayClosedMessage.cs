namespace SkipMaster.Messaging.Events;

/// <summary>
/// Служебный маркер закрытия учебного дня - публикуется студентом строго после всех исходов дня.
/// </summary>
public sealed record DayClosedMessage(int Day);
