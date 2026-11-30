using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Readiness;
using SkipMaster.StudentClient.Teachers;
using Xunit;

namespace SkipMaster.Tests;

public class ServiceReadinessWaiterTests
{
    [Fact]
    public async Task WaitAllTeachersAsync_ServicesAppearLater_WaitsAndContinues()
    {
        // первый круг опроса - все сервисы лежат, дальше поднялись
        var outcomes = new Queue<bool>(
            Enumerable.Repeat(false, 6).Concat(Enumerable.Repeat(true, 60)));
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult(outcomes.Count > 0 && outcomes.Dequeue()));

        var waiter = new ServiceReadinessWaiter(
            teachers.Object,
            Mock.Of<ILogger<ServiceReadinessWaiter>>(),
            TimeSpan.FromSeconds(5),
            TimeSpan.FromMilliseconds(10));

        bool ready = await waiter.WaitAllTeachersAsync(CancellationToken.None);

        Assert.True(ready);
        teachers.Verify(
            t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(12)); // минимум два круга по всем предметам
    }

    [Fact]
    public async Task WaitAllTeachersAsync_Timeout_ReturnsFalse()
    {
        var teachers = new Mock<ITeacherClient>();
        teachers.Setup(t => t.CheckHealthAsync(It.IsAny<Subject>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var waiter = new ServiceReadinessWaiter(
            teachers.Object,
            Mock.Of<ILogger<ServiceReadinessWaiter>>(),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(10));

        bool ready = await waiter.WaitAllTeachersAsync(CancellationToken.None);

        Assert.False(ready);
    }
}
