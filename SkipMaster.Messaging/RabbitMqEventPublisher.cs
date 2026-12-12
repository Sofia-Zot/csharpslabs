using System;
using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using SkipMaster.Messaging.Events;

namespace SkipMaster.Messaging;

/// <summary>
/// Публикация событий в очередь RabbitMQ; подключение открывается лениво, при первой публикации.
/// Канал создается с publisher confirms: успешная публикация - это подтверждение брокера,
/// а не факт локальной отправки; брокер не подтвердил (nack/return) - бросается исключение
/// (повторы с паузой делает вызывающий код).
/// </summary>
public sealed class RabbitMqEventPublisher : IEventPublisher, IAsyncDisposable
{
    private static readonly CreateChannelOptions ConfirmingChannelOptions = new(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true);

    private readonly RabbitMqOptions _options;
    private readonly Func<CancellationToken, Task<IChannel>>? _channelFactory;

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqEventPublisher(RabbitMqOptions options)
        : this(options, channelFactory: null)
    {
    }

    // тестовый шов: фабрика канала с контролируемым поведением confirms
    internal RabbitMqEventPublisher(RabbitMqOptions options, Func<CancellationToken, Task<IChannel>>? channelFactory)
    {
        _options = options;
        _channelFactory = channelFactory;
    }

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

        try
        {
            // с tracking-ом публикация завершается только после подтверждения брокером
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: _options.Queue,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        catch (PublishException exception)
        {
            // брокер не подтвердил прием - состояние канала неопределенно, сбрасываем его
            await DropChannelAsync();
            throw new InvalidOperationException(
                $"Брокер RabbitMQ не подтвердил прием сообщения (publisher confirm): {exception.Message}",
                exception);
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await DropChannelAsync();

        _channel = _channelFactory != null
            ? await _channelFactory(cancellationToken)
            : await CreateChannelAsync(cancellationToken);

        await _channel.QueueDeclareAsync(
            queue: _options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        return _channel;
    }

    private async Task<IChannel> CreateChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is not { IsOpen: true })
        {
            if (_connection != null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory { Uri = new Uri(_options.Uri) };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
        }

        return await _connection.CreateChannelAsync(ConfirmingChannelOptions, cancellationToken);
    }

    private async Task DropChannelAsync()
    {
        if (_channel != null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }
}
