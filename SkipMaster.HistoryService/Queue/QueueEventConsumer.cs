using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.HistoryService.History;
using SkipMaster.Messaging;
using SkipMaster.Messaging.Events;

namespace SkipMaster.HistoryService.Queue;

/// <summary>
/// Обработчик событий очереди - пишет исходы в хранилище, маркер закрытия дня помечает день готовым.
/// </summary>
public sealed class QueueEventConsumer(IHistoryStore store, ILogger<QueueEventConsumer> logger) : IEventConsumer
{
    public async Task HandleAskResultAsync(AskResultMessage message, CancellationToken cancellationToken)
    {
        await store.RecordAsync(message.Day, message.Subject, message.Asked, cancellationToken);
        logger.LogInformation(
            "Исход из очереди: день {Day}, {Subject}, спросили - {Asked}",
            message.Day,
            message.Subject,
            message.Asked);
    }

    public async Task HandleDayClosedAsync(DayClosedMessage message, CancellationToken cancellationToken)
    {
        await store.MarkDayReadyAsync(message.Day, cancellationToken);
        logger.LogInformation("День {Day} закрыт маркером - готовность подтверждена", message.Day);
    }
}
