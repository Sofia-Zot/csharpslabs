using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkipMaster.Messaging;

namespace SkipMaster.HistoryService.Queue;

/// <summary>
/// Фоновый цикл чтения очереди - при обрыве переподключается, endpoint'ы сервиса не страдают.
/// </summary>
public sealed class QueueConsumerHostedService(
    RabbitMqEventListener listener,
    ILogger<QueueConsumerHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await listener.RunAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError("Чтение очереди прервано ({Message}) - переподключение через 5 с", exception.Message);
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
        }
    }
}
