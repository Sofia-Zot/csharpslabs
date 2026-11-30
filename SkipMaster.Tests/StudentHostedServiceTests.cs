using System;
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
    public async Task StartAsync_TeachersNeverReady_StopsGracefullyWithoutRunningDays()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var store = new Mock<ISemesterStore>();
        var lifetime = new Mock<IHostApplicationLifetime>();
        TestableHostedService service = CreateService(teachers.Object, store.Object, lifetime.Object);

        // детерминированный запуск без жизненного цикла хоста - до штатного завершения
        await service.RunAsync(CancellationToken.None);

        lifetime.Verify(l => l.StopApplication(), Times.AtLeastOnce);
        store.Verify(
            s => s.SaveProgressAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>()),
            Times.Never);
    }

    [Fact]
    public async Task StartAsync_TeacherDiesMidDays_StopsGracefullyWithMessageOnly()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        teachers.Setup(t => t.AskAsync(It.IsAny<Subject>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("сервис преподавателя пропал"));
        var store = new Mock<ISemesterStore>();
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
                (Exception?)null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        store.Verify(
            s => s.SaveProgressAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>()),
            Times.Never);
    }

    private static bool IsServiceUnavailableMessage(object state)
    {
        return state.ToString()?.Contains("Сервис недоступен") == true;
    }

    // дает тесту детерминированно дождаться штатного завершения ExecuteAsync
    private sealed class TestableHostedService : StudentHostedService
    {
        public TestableHostedService(
            SessionStartupState startup,
            IOptions<StudentOptions> options,
            ServiceOrchestrator orchestrator,
            ServiceReadinessWaiter readiness,
            ISemesterStore store,
            StudentDayRunner runner,
            IHostApplicationLifetime lifetime,
            ILogger<StudentHostedService> logger)
            : base(startup, options, orchestrator, readiness, store, runner, lifetime, logger)
        {
        }

        public Task RunAsync(CancellationToken cancellationToken)
        {
            return ExecuteAsync(cancellationToken);
        }
    }

    private static TestableHostedService CreateService(
        ITeacherClient teachers,
        ISemesterStore store,
        IHostApplicationLifetime lifetime,
        Mock<ILogger<StudentHostedService>>? logger = null)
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
            new SessionStartupState(),
            options,
            orchestrator,
            readiness,
            store,
            runner,
            lifetime,
            logger?.Object ?? Mock.Of<ILogger<StudentHostedService>>());
    }
}
