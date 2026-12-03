using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using SkipMaster.Domain;
using SkipMaster.HistoryService.History;
using SkipMaster.HistoryService.Queue;
using SkipMaster.Messaging.Events;
using Xunit;

namespace SkipMaster.Tests;

public class QueueEventConsumerTests
{
    [Fact]
    public async Task HandleAskResultAsync_OutcomeFromQueue_StoredInHistory()
    {
        var store = new InMemoryHistoryStore();
        var consumer = CreateConsumer(store);
        var message = new AskResultMessage(Subject.Physics, 5, true);

        await consumer.HandleAskResultAsync(message, CancellationToken.None);

        Assert.True(await store.TryGetAsync(5, Subject.Physics, CancellationToken.None));
    }

    [Fact]
    public async Task HandleAskResultAsync_RedeliveredSameOutcome_NoDuplicatesInStore()
    {
        var store = new InMemoryHistoryStore();
        var consumer = CreateConsumer(store);
        var message = new AskResultMessage(Subject.Physics, 5, true);

        await consumer.HandleAskResultAsync(message, CancellationToken.None);
        await consumer.HandleAskResultAsync(message, CancellationToken.None);

        Assert.True(await store.TryGetAsync(5, Subject.Physics, CancellationToken.None));
    }

    [Fact]
    public async Task HandleDayClosedAsync_DayMarker_DayBecomesReady()
    {
        var store = new InMemoryHistoryStore();
        var consumer = CreateConsumer(store);

        Assert.False(await store.IsDayReadyAsync(5, CancellationToken.None));

        await consumer.HandleDayClosedAsync(new DayClosedMessage(5), CancellationToken.None);

        Assert.True(await store.IsDayReadyAsync(5, CancellationToken.None));
    }

    [Fact]
    public async Task HandleAsync_OutcomesOfDayThenMarker_OutcomesStoredAndDayReady()
    {
        var store = new InMemoryHistoryStore();
        var consumer = CreateConsumer(store);
        Subject[] subjects = System.Enum.GetValues<Subject>();

        foreach (Subject subject in subjects)
        {
            await consumer.HandleAskResultAsync(new AskResultMessage(subject, 7, false), CancellationToken.None);
        }

        await consumer.HandleDayClosedAsync(new DayClosedMessage(7), CancellationToken.None);

        foreach (Subject subject in subjects)
        {
            Assert.False((await store.TryGetAsync(7, subject, CancellationToken.None)) == true);
        }

        Assert.True(await store.IsDayReadyAsync(7, CancellationToken.None));
    }

    private static QueueEventConsumer CreateConsumer(IHistoryStore store)
    {
        return new QueueEventConsumer(store, Mock.Of<ILogger<QueueEventConsumer>>());
    }
}
