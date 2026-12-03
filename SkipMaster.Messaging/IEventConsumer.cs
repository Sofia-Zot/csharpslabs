using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Messaging.Events;

namespace SkipMaster.Messaging;

/// <summary>
/// Обработчик событий очереди на стороне Сервиса Истории - подтверждение только после записи.
/// </summary>
public interface IEventConsumer
{
    Task HandleAskResultAsync(AskResultMessage message, CancellationToken cancellationToken);

    Task HandleDayClosedAsync(DayClosedMessage message, CancellationToken cancellationToken);
}
