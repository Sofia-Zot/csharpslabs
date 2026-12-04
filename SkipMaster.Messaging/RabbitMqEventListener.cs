using System;
using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SkipMaster.Messaging.Events;

namespace SkipMaster.Messaging;

/// <summary>
/// Читает события из очереди RabbitMQ и передает обработчику; ack - только после успешной обработки.
/// </summary>
public sealed class RabbitMqEventListener(RabbitMqOptions options, IEventConsumer consumer) : IAsyncDisposable
{
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory { Uri = new Uri(options.Uri) };
        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(
            queue: options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        // по одному сообщению за раз - порядок внутри дня важен для барьера дня
        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: cancellationToken);

        var queueConsumer = new AsyncEventingBasicConsumer(_channel);
        queueConsumer.ReceivedAsync += (_, eventArgs) => ProcessAsync(eventArgs, cancellationToken);
        string consumerTag = await _channel.BasicConsumeAsync(
            queue: options.Queue,
            autoAck: false,
            consumer: queueConsumer,
            cancellationToken: cancellationToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // штатная остановка по токену
        }
        finally
        {
            await _channel.BasicCancelAsync(consumerTag, cancellationToken: CancellationToken.None);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel != null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection != null)
        {
            await _connection.DisposeAsync();
        }
    }

    private async Task ProcessAsync(BasicDeliverEventArgs eventArgs, CancellationToken cancellationToken)
    {
        try
        {
            object message = QueueMessageSerializer.Deserialize(eventArgs.Body.ToArray());
            await DispatchAsync(message, cancellationToken);
            await _channel!.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (MessageFormatException)
        {
            // нечитаемое сообщение - повторять бессмысленно
            await _channel!.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
        }
        catch (Exception)
        {
            // ошибка обработки - вернем в очередь, upsert в Истории переживет повторную доставку
            await _channel!.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
        }
    }

    private async Task DispatchAsync(object message, CancellationToken cancellationToken)
    {
        if (message is AskResultMessage askResult)
        {
            await consumer.HandleAskResultAsync(askResult, cancellationToken);
            return;
        }

        if (message is DayClosedMessage dayClosed)
        {
            await consumer.HandleDayClosedAsync(dayClosed, cancellationToken);
            return;
        }

        throw new MessageFormatException($"Неизвестный тип сообщения: {message.GetType().Name}");
    }
}
