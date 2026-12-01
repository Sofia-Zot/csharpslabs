using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using SkipMaster.Domain;
using SkipMaster.StudentClient;
using SkipMaster.StudentClient.DayRunning;
using SkipMaster.StudentClient.History;
using SkipMaster.StudentClient.Orchestration;
using SkipMaster.StudentClient.Readiness;
using SkipMaster.StudentClient.Startup;
using SkipMaster.StudentClient.Teachers;
using Xunit;

namespace SkipMaster.Tests;

public class StudentHostedServiceTests
{
    [Fact]
    public async Task RunAsync_TeachersNeverReady_StopsGracefullyWithoutRunningDays()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var store = new Mock<IStudentRunStore>();
        var lifetime = new Mock<IHostApplicationLifetime>();
        TestableHostedService service = CreateService(teachers.Object, store.Object, lifetime.Object);

        // детерминированный запуск без жизненного цикла хоста - до штатного завершения
        await service.RunAsync(CancellationToken.None);

        lifetime.Verify(l => l.StopApplication(), Times.AtLeastOnce);
        store.Verify(s => s.SaveDayAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<RunOutcome>>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_TeacherDiesMidDays_StopsGracefullyWithMessageOnly()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        teachers.Setup(t => t.AskAsync(It.IsAny<Subject>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("сервис преподавателя пропал"));
        var store = new Mock<IStudentRunStore>();
        var lifetime = new Mock<IHostApplicationLifetime>();
        var logger = new Mock<ILogger<StudentHostedService>>();
        TestableHostedService service = CreateService(teachers.Object, store.Object, lifetime.Object, logger);

        await service.RunAsync(CancellationToken.None);

        lifetime.Verify(l => l.StopApplication(), Times.AtLeastOnce);
        // штатная остановка - одно понятное сообщение, без объекта исключения в логе
        logger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => IsServiceUnavailableMessage(state)),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        store.Verify(s => s.SaveDayAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<RunOutcome>>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_NewMode_CreatesNewRunAndLeavesUnfinishedUntouched()
    {
        var teachers = HealthyTeachers();
        using var cts = new CancellationTokenSource();
        var store = new Mock<IStudentRunStore>();
        store.Setup(s => s.CreateRunAsync()).ReturnsAsync(5);
        store.Setup(s => s.SaveDayAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<RunOutcome>>()))
            .Callback(() => cts.Cancel())
            .Returns(Task.CompletedTask);
        var history = new Mock<IHistoryClient>();
        TestableHostedService service = CreateService(
            teachers.Object, store.Object, Mock.Of<IHostApplicationLifetime>(), history: history);

        await service.RunAsync(cts.Token);

        store.Verify(s => s.LoadUnfinishedAsync(), Times.Never);
        store.Verify(s => s.CreateRunAsync(), Times.Once);
        store.Verify(
            s => s.SaveDayAsync(5, 2, It.IsAny<int>(), false, It.IsAny<IReadOnlyList<RunOutcome>>()),
            Times.Once);
        // студент в Сервис Истории не пишет (писатель - преподаватель), сидирования при New нет
        history.Verify(h => h.RecordAsync(It.IsAny<RunOutcome>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_Always_MigratesSchemaBeforeTouchingRunStore()
    {
        var calls = new List<string>();
        using var cts = new CancellationTokenSource();
        var store = new Mock<IStudentRunStore>();
        store.Setup(s => s.CreateRunAsync())
            .Callback(() => calls.Add("create"))
            .ReturnsAsync(5);
        store.Setup(s => s.SaveDayAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<RunOutcome>>()))
            .Callback(() => cts.Cancel())
            .Returns(Task.CompletedTask);
        var migrator = new Mock<ISchemaMigrator>();
        migrator.Setup(m => m.MigrateAsync(It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add("migrate"))
            .Returns(Task.CompletedTask);
        TestableHostedService service = CreateService(
            HealthyTeachers().Object,
            store.Object,
            Mock.Of<IHostApplicationLifetime>(),
            migrator: migrator);

        await service.RunAsync(cts.Token);

        migrator.Verify(m => m.MigrateAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(new[] { "migrate", "create" }, calls);
    }

    [Fact]
    public async Task RunAsync_ContinueMode_RestoresProgressAndSeedsHistory()
    {
        // как из student_run_outcomes: все шесть предметов последнего прожитого дня
        var lastDayOutcomes = Enum.GetValues<Subject>()
            .Select((subject, index) => new RunOutcome(4, subject, Asked: index % 2 == 0))
            .ToArray();
        var teachers = HealthyTeachers();
        using var cts = new CancellationTokenSource();
        var store = new Mock<IStudentRunStore>();
        store.Setup(s => s.LoadUnfinishedAsync())
            .ReturnsAsync(new StudentRun(7, 5, 21, lastDayOutcomes));
        store.Setup(s => s.SaveDayAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<RunOutcome>>()))
            .Callback(() => cts.Cancel())
            .Returns(Task.CompletedTask);
        var history = new Mock<IHistoryClient>();
        TestableHostedService service = CreateService(
            teachers.Object,
            store.Object,
            Mock.Of<IHostApplicationLifetime>(),
            history: history,
            continueSession: true);

        await service.RunAsync(cts.Token);

        history.Verify(
            h => h.RecordAsync(It.Is<RunOutcome>(o => o.Day == 4), It.IsAny<CancellationToken>()),
            Times.Exactly(6));
        store.Verify(s => s.CreateRunAsync(), Times.Never);
        store.Verify(
            s => s.SaveDayAsync(7, 6, It.IsAny<int>(), false, It.IsAny<IReadOnlyList<RunOutcome>>()),
            Times.Once);
    }

    private static bool IsServiceUnavailableMessage(object? state)
    {
        return state?.ToString()?.Contains("Сервис недоступен") == true;
    }

    // дает тесту детерминированно дождаться штатного завершения ExecuteAsync
    private sealed class TestableHostedService : StudentHostedService
    {
        public TestableHostedService(
            SessionStartupState startup,
            IOptions<StudentOptions> options,
            ServiceOrchestrator orchestrator,
            ServiceReadinessWaiter readiness,
            ISchemaMigrator schemaMigrator,
            IStudentRunStore store,
            IHistoryClient history,
            StudentDayRunner runner,
            IHostApplicationLifetime lifetime,
            ILogger<StudentHostedService> logger)
            : base(startup, options, orchestrator, readiness, schemaMigrator, store, history, runner, lifetime, logger)
        {
        }

        public Task RunAsync(CancellationToken cancellationToken)
        {
            return ExecuteAsync(cancellationToken);
        }
    }

    private static Mock<ITeacherClient> HealthyTeachers()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        teachers.Setup(t => t.AskAsync(It.IsAny<Subject>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        return teachers;
    }

    private static TestableHostedService CreateService(
        ITeacherClient teachers,
        IStudentRunStore store,
        IHostApplicationLifetime lifetime,
        Mock<ILogger<StudentHostedService>>? logger = null,
        Mock<IHistoryClient>? history = null,
        Mock<ISchemaMigrator>? migrator = null,
        bool continueSession = false)
    {
        var options = Options.Create(new StudentOptions
        {
            DayDelayMilliseconds = 0,
            Orchestration = new OrchestrationOptions { Enabled = false },
        });

        var plan = Enumerable.Repeat(true, 6).ToArray();
        var strategy = new Mock<ISkipStrategy>();
        strategy.Setup(s => s.DecideDay(It.IsAny<int>(), It.IsAny<IReadOnlyStudentHistory>()))
            .Returns(plan);

        var runner = new StudentDayRunner(teachers, strategy.Object, new ClientStudentHistory());
        var orchestrator = new ServiceOrchestrator(options, Mock.Of<ILogger<ServiceOrchestrator>>());
        var readiness = new ServiceReadinessWaiter(
            teachers,
            Mock.Of<ILogger<ServiceReadinessWaiter>>(),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(10));

        return new TestableHostedService(
            new SessionStartupState { ContinueSession = continueSession },
            options,
            orchestrator,
            readiness,
            migrator?.Object ?? Mock.Of<ISchemaMigrator>(),
            store,
            history?.Object ?? Mock.Of<IHistoryClient>(),
            runner,
            lifetime,
            logger?.Object ?? Mock.Of<ILogger<StudentHostedService>>());
    }
}
