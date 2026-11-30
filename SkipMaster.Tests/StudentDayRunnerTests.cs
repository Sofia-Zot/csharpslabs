using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using SkipMaster.Domain;
using SkipMaster.StudentClient.DayRunning;
using SkipMaster.StudentClient.History;
using Xunit;

namespace SkipMaster.Tests;

public class StudentDayRunnerTests
{
    [Fact]
    public async Task MakeStepAsync_AttendedAllAndNobodyAsked_PleasureIsPieOnly()
    {
        var runner = CreateRunner(attendAll: true, out FakeTeachers teachers);
        teachers.Asked = false;

        await runner.MakeStepAsync(CancellationToken.None);

        Assert.Equal(1, runner.TotalPleasure);
        Assert.Equal(2, runner.CurrentDay);
        Assert.False(runner.Exploded);
        Assert.Equal(6, teachers.AskCount);
    }

    [Fact]
    public async Task MakeStepAsync_SkippedAndNotAsked_PleasurePerSubjectPlusPie()
    {
        var runner = CreateRunner(attendAll: false, out FakeTeachers teachers);
        teachers.Asked = false;

        await runner.MakeStepAsync(CancellationToken.None);

        Assert.Equal(7, runner.TotalPleasure);
    }

    [Fact]
    public async Task MakeStepAsync_AttendedAndAsked_NoExplosionPleasureIsPieOnly()
    {
        var runner = CreateRunner(attendAll: true, out FakeTeachers teachers);
        teachers.Asked = true;

        await runner.MakeStepAsync(CancellationToken.None);

        Assert.False(runner.Exploded);
        Assert.Equal(1, runner.TotalPleasure);
    }

    [Fact]
    public async Task MakeStepAsync_SkipAndAsked_ExplodesZeroesPleasureAndStops()
    {
        var runner = CreateRunner(attendAll: false, out FakeTeachers teachers);
        teachers.Asked = false;
        await runner.MakeStepAsync(CancellationToken.None);
        runner.Restore(new SessionProgress(2, 5));

        teachers.Asked = true;
        await runner.MakeStepAsync(CancellationToken.None);

        Assert.True(runner.Exploded);
        Assert.Equal(0, runner.TotalPleasure);

        int dayBefore = runner.CurrentDay;
        int asksBefore = teachers.AskCount;

        await runner.MakeStepAsync(CancellationToken.None);
        Assert.Equal(dayBefore, runner.CurrentDay);
        Assert.Equal(asksBefore, teachers.AskCount);
    }

    [Fact]
    public void Restore_SetsDayAndPleasure_AverageCountsCompletedDays()
    {
        var runner = CreateRunner(attendAll: true, out _);

        runner.Restore(new SessionProgress(3, 10));

        Assert.Equal(3, runner.CurrentDay);
        Assert.Equal(10, runner.TotalPleasure);
        Assert.Equal(5.0, runner.AveragePerDay);
    }

    [Fact]
    public async Task MakeStepAsync_WritesAttendedOutcomesToHistoryService_SkippedNotWritten()
    {
        var historyClient = new Mock<IHistoryClient>();
        var runner = CreateRunner(attendAll: false, out FakeTeachers teachers, historyClient);
        teachers.Asked = false;

        await runner.MakeStepAsync(CancellationToken.None);

        // посещённых пар нет - в Сервис Истории ничего не уходит
        historyClient.Verify(
            h => h.RecordAsync(It.IsAny<RunOutcome>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task MakeStepAsync_AttendedPairs_RecordedToHistoryService()
    {
        var historyClient = new Mock<IHistoryClient>();
        var runner = CreateRunner(attendAll: true, out FakeTeachers teachers, historyClient);
        teachers.Asked = true;

        await runner.MakeStepAsync(CancellationToken.None);

        historyClient.Verify(
            h => h.RecordAsync(It.Is<RunOutcome>(o => o.Day == 1 && o.Asked), It.IsAny<CancellationToken>()),
            Times.Exactly(6));
    }

    private static StudentDayRunner CreateRunner(
        bool attendAll,
        out FakeTeachers teachers,
        Mock<IHistoryClient>? historyClient = null)
    {
        teachers = new FakeTeachers();

        var plan = Enumerable.Repeat(attendAll, 6).ToArray();
        var strategy = new Mock<ISkipStrategy>();
        strategy.Setup(s => s.DecideDay(It.IsAny<int>(), It.IsAny<IReadOnlyStudentHistory>()))
            .Returns(plan);

        return new StudentDayRunner(
            teachers,
            strategy.Object,
            new ClientStudentHistory(),
            historyClient?.Object ?? Mock.Of<IHistoryClient>());
    }
}
