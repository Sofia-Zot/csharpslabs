using System;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.Messaging;
using SkipMaster.Messaging.Events;

namespace SkipMaster.TeacherService.HistorySync;

/// <summary>
/// Писатель исходов в Сервис Истории через очередь RabbitMQ - с повторами при сбоях публикации.
/// </summary>
public sealed class QueueHistoryWriter(IEventPublisher publisher) : IHistoryWriter
{
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public async Task RecordOutcomeAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken)
    {
        var message = new AskResultMessage(subject, day, asked);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await publisher.PublishAsync(message, cancellationToken);
                return;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay, cancellationToken);
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Очередь RabbitMQ недоступна - исход опроса не опубликован: {exception.Message}",
                    exception);
            }
        }
    }
}
