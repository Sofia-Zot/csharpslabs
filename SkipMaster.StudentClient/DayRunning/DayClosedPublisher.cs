using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.Messaging;
using SkipMaster.Messaging.Events;

namespace SkipMaster.StudentClient.DayRunning;

/// <summary>
/// Публикация маркера закрытия дня в очередь - строго после всех ответов преподавателей дня.
/// Маркер несет список посещенных предметов: История считает день готовым только при полноте
/// списка исходами, поэтому опережающий маркер не ломает барьер дня.
/// </summary>
public sealed class DayClosedPublisher(IEventPublisher publisher)
{
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public async Task PublishAsync(int day, IReadOnlyList<Subject> attendedSubjects, CancellationToken cancellationToken)
    {
        var message = new DayClosedMessage(day, attendedSubjects);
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
                    $"Очередь RabbitMQ недоступна - день {day} не закрыт: {exception.Message}",
                    exception);
            }
        }
    }
}
