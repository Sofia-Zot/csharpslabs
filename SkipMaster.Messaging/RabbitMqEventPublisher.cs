using System;
using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;
using SkipMaster.Messaging.Events;

namespace SkipMaster.Messaging;

/// <summary>
/// Публикация событий в очередь RabbitMQ; подключение открывается лениво, при первой публикации.
/// </summary>
public sealed class RabbitMqEventPublisher(RabbitMqOptions options) : IEventPublisher, IAsyncDisposable
{
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(AskResultMessage message, CancellationToken cancellationToken)
    {
        byte[] body = QueueMessageSerializer.SerializeAskResult(message);
        await PublishAsync(body, cancellationToken);
    }

    public async Task PublishAsync(DayClosedMessage message, CancellationToken cancellationToken)
    {
        byte[] body = QueueMessageSerializer.SerializeDayClosed(message);
        await PublishAsync(body, cancellationToken);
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

    private async Task PublishAsync(byte[] body, CancellationToken cancellationToken)
    {
        IChannel channel = await GetChannelAsync(cancellationToken);
        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: options.Queue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
        {
            return _channel;
        }

        if (_connection is not { IsOpen: true })
        {
            if (_channel != null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            if (_connection != null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory { Uri = new Uri(options.Uri) };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
        }

        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _channel.QueueDeclareAsync(
            queue: options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        return _channel;
    }
}
