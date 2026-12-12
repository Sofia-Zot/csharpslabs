using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using SkipMaster.Domain;
using SkipMaster.Messaging;
using SkipMaster.Messaging.Events;
using SkipMaster.TeacherService.HistorySync;
using Xunit;

namespace SkipMaster.Tests;

public class RabbitMqEventPublisherTests
{
    [Fact]
    public async Task PublishAsync_BrokerDoesNotConfirm_ThrowsAndDropsChannel()
    {
        var options = new RabbitMqOptions();
        var channel = CreateChannelMock();
        channel
            .Setup(c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()))
            .Throws(new PublishException(1UL, false, "broker вернул nack"));
        int factoryCalls = 0;
        var publisher = new RabbitMqEventPublisher(options, _ =>
        {
            factoryCalls++;
            return Task.FromResult(channel.Object);
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => publisher.PublishAsync(new AskResultMessage(Subject.Physics, 5, true), CancellationToken.None));

        Assert.Contains("publisher confirm", exception.Message);
        Assert.Equal(1, factoryCalls);
    }

    [Fact]
    public async Task RecordOutcomeAsync_FirstPublishWithoutConfirm_RetriesAndSucceeds()
    {
        var options = new RabbitMqOptions();
        var failingChannel = CreateChannelMock();
        failingChannel
            .Setup(c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()))
            .Throws(new PublishException(1UL, false, "broker вернул nack"));
        var healthyChannel = CreateChannelMock();

        var channels = new Queue<IChannel>(new[] { failingChannel.Object, healthyChannel.Object });
        var publisher = new RabbitMqEventPublisher(options, _ => Task.FromResult(channels.Dequeue()));
        var writer = new QueueHistoryWriter(publisher);

        // первая попытка без confirm - ретрай; вторая подтверждена - исход опубликован
        await writer.RecordOutcomeAsync(5, Subject.Physics, true, CancellationToken.None);

        failingChannel.Verify(
            c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        healthyChannel.Verify(
            c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        // неподтвержденный канал сброшен, здоровый остался у паблишера
        failingChannel.Verify(c => c.DisposeAsync(), Times.Once);
        healthyChannel.Verify(c => c.DisposeAsync(), Times.Never);
    }

    [Fact]
    public async Task PublishAsync_MarkerCarriesAttendedSubjects_SerializedIntoBody()
    {
        var options = new RabbitMqOptions();
        ReadOnlyMemory<byte> body = default;
        var channel = CreateChannelMock();
        channel
            .Setup(c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, string, bool, BasicProperties, ReadOnlyMemory<byte>, CancellationToken>(
                (_, _, _, _, messageBody, _) => body = messageBody)
            .Returns(ValueTask.CompletedTask);
        var publisher = new RabbitMqEventPublisher(options, _ => Task.FromResult(channel.Object));

        await publisher.PublishAsync(
            new DayClosedMessage(4, new[] { Subject.Calculus, Subject.English }),
            CancellationToken.None);

        string json = System.Text.Encoding.UTF8.GetString(body.Span);
        Assert.Contains("\"day\":4", json);
        Assert.Contains("attendedSubjects", json);
    }

    private static Mock<IChannel> CreateChannelMock()
    {
        var channel = new Mock<IChannel>();
        channel
            .Setup(c => c.QueueDeclareAsync(
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<bool>(),
                It.IsAny<bool>(),
                It.IsAny<IDictionary<string, object?>>(),
                It.IsAny<bool>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueueDeclareOk("skipmaster-ask-outcomes", 0, 0));
        channel
            .Setup(c => c.BasicPublishAsync<BasicProperties>(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<BasicProperties>(),
                It.IsAny<ReadOnlyMemory<byte>>(),
                It.IsAny<CancellationToken>()))
            .Returns(ValueTask.CompletedTask);
        return channel;
    }
}
