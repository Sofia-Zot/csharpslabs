using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Messaging.Events;

namespace SkipMaster.Messaging;

/// <summary>
/// Публикация событий в очередь - вызывающий код не зависит от RabbitMQ.
/// </summary>
public interface IEventPublisher
{
    Task PublishAsync(AskResultMessage message, CancellationToken cancellationToken);

    Task PublishAsync(DayClosedMessage message, CancellationToken cancellationToken);
}
