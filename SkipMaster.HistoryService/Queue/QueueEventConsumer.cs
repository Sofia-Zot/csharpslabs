using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.HistoryService.History;
using SkipMaster.Messaging;
using SkipMaster.Messaging.Events;

namespace SkipMaster.HistoryService.Queue;

/// <summary>
/// Обработчик событий очереди - пишет исходы в хранилище; маркер закрытия дня фиксирует
/// ожидание: день готов только когда маркер получен И все исходы по посещенным предметам
/// из его списка записаны (маркер может прийти раньше исходов - это штатно).
/// </summary>
public sealed class QueueEventConsumer(
    IHistoryStore store,
    DayReadinessTracker readiness,
    ILogger<QueueEventConsumer> logger) : IEventConsumer
{
    public async Task HandleAskResultAsync(AskResultMessage message, CancellationToken cancellationToken)
    {
        await store.RecordAsync(message.Day, message.Subject, message.Asked, cancellationToken);
        bool dayCompleted = readiness.RegisterOutcome(message.Day, message.Subject);
        logger.LogInformation(
            "Исход из очереди: день {Day}, {Subject}, спросили - {Asked}{Completion}",
            message.Day,
            message.Subject,
            message.Asked,
            dayCompleted ? " - день дозрел, готовность подтверждена" : string.Empty);
    }

    public Task HandleDayClosedAsync(DayClosedMessage message, CancellationToken cancellationToken)
    {
        bool ready = readiness.RegisterMarker(message.Day, message.AttendedSubjects);
        logger.LogInformation(
            ready
                ? "День {Day} закрыт маркером - готовность подтверждена"
                : "Маркер дня {Day} получен раньше части исходов - ждем недостающие",
            message.Day);
        return Task.CompletedTask;
    }
}
