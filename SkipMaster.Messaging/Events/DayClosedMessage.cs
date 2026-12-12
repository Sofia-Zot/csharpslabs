using System.Collections.Generic;
using SkipMaster.Domain;

namespace SkipMaster.Messaging.Events;

/// <summary>
/// Служебный маркер закрытия учебного дня - публикуется студентом строго после всех ответов
/// преподавателей дня. Несет список посещенных предметов: Сервис Истории считает день готовым,
/// только когда маркер получен И исходы по всем перечисленным предметам записаны.
/// </summary>
public sealed record DayClosedMessage(int Day, IReadOnlyList<Subject> AttendedSubjects);
