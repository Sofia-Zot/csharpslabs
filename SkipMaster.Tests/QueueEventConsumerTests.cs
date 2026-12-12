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
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);
        var message = new AskResultMessage(Subject.Physics, 5, true);

        await consumer.HandleAskResultAsync(message, CancellationToken.None);

        Assert.True(await store.TryGetAsync(5, Subject.Physics, CancellationToken.None));
    }

    [Fact]
    public async Task HandleAskResultAsync_RedeliveredSameOutcome_NoDuplicatesInStore()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);
        var message = new AskResultMessage(Subject.Physics, 5, true);

        await consumer.HandleAskResultAsync(message, CancellationToken.None);
        await consumer.HandleAskResultAsync(message, CancellationToken.None);

        Assert.True(await store.TryGetAsync(5, Subject.Physics, CancellationToken.None));
    }

    [Fact]
    public async Task HandleDayClosedAsync_MarkerWithoutOutcomes_ListedSubjectsNotReadyUntilTheyArrive()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);

        // маркер обогнал исход - день еще не готов
        await consumer.HandleDayClosedAsync(
            new DayClosedMessage(5, new[] { Subject.Physics, Subject.English }),
            CancellationToken.None);
        Assert.False(readiness.IsReady(5));

        await consumer.HandleAskResultAsync(new AskResultMessage(Subject.Physics, 5, true), CancellationToken.None);
        Assert.False(readiness.IsReady(5));

        // последний недостающий исход закрыл день
        await consumer.HandleAskResultAsync(new AskResultMessage(Subject.English, 5, false), CancellationToken.None);
        Assert.True(readiness.IsReady(5));
    }

    [Fact]
    public async Task HandleAsync_OutcomesOfDayThenMarker_DayReadyWhenMarkerArrives()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);
        Subject[] subjects = System.Enum.GetValues<Subject>();

        foreach (Subject subject in subjects)
        {
            await consumer.HandleAskResultAsync(new AskResultMessage(subject, 7, false), CancellationToken.None);
        }

        Assert.False(readiness.IsReady(7));

        await consumer.HandleDayClosedAsync(new DayClosedMessage(7, subjects), CancellationToken.None);

        Assert.True(readiness.IsReady(7));
    }

    [Fact]
    public async Task HandleDayClosedAsync_EmptyAttendedList_DayReadyImmediately()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);

        await consumer.HandleDayClosedAsync(new DayClosedMessage(3, System.Array.Empty<Subject>()), CancellationToken.None);

        Assert.True(readiness.IsReady(3));
    }

    [Fact]
    public async Task HandleDayClosedAsync_DuplicateMarkerAndOutcomes_ReadyStaysIdempotent()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);
        var marker = new DayClosedMessage(5, new[] { Subject.Physics });

        await consumer.HandleDayClosedAsync(marker, CancellationToken.None);
        await consumer.HandleAskResultAsync(new AskResultMessage(Subject.Physics, 5, true), CancellationToken.None);
        Assert.True(readiness.IsReady(5));

        // повторная доставка маркера и исхода ничего не ломает
        await consumer.HandleDayClosedAsync(marker, CancellationToken.None);
        await consumer.HandleAskResultAsync(new AskResultMessage(Subject.Physics, 5, true), CancellationToken.None);

        Assert.True(readiness.IsReady(5));
        Assert.True(await store.TryGetAsync(5, Subject.Physics, CancellationToken.None));
    }

    [Fact]
    public async Task HandleDayClosedAsync_SkippedSubjectsNotInList_DayReadyWithoutTheirOutcomes()
    {
        var store = new InMemoryHistoryStore();
        var readiness = new DayReadinessTracker();
        var consumer = CreateConsumer(store, readiness);

        // посещена одна пара, остальные прогулены - ждем только ее исход
        await consumer.HandleDayClosedAsync(new DayClosedMessage(9, new[] { Subject.Calculus }), CancellationToken.None);
        Assert.False(readiness.IsReady(9));

        await consumer.HandleAskResultAsync(new AskResultMessage(Subject.Calculus, 9, false), CancellationToken.None);

        Assert.True(readiness.IsReady(9));
    }

    private static QueueEventConsumer CreateConsumer(IHistoryStore store, DayReadinessTracker readiness)
    {
        return new QueueEventConsumer(store, readiness, Mock.Of<ILogger<QueueEventConsumer>>());
    }
}
