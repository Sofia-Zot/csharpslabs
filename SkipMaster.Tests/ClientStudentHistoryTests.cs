using SkipMaster.Domain;
using SkipMaster.StudentClient.History;
using Xunit;

namespace SkipMaster.Tests;

public class ClientStudentHistoryTests
{
    [Fact]
    public void WasAsked_AttendedDay_ReturnsRecordedOutcome()
    {
        var history = new ClientStudentHistory();
        history.Record(day: 1, Subject.Calculus, attended: true, asked: true);

        Assert.True(history.WasAsked(1, Subject.Calculus));
        Assert.True(history.Attended(1, Subject.Calculus));
    }

    [Fact]
    public void WasAsked_SkippedDay_OutcomeStaysUnknown()
    {
        var history = new ClientStudentHistory();
        history.Record(day: 2, Subject.Physics, attended: false, asked: true);

        Assert.Null(history.WasAsked(2, Subject.Physics));
        Assert.False(history.Attended(2, Subject.Physics));
    }

    [Fact]
    public void WasAsked_DayNotRecorded_ReturnsNull()
    {
        var history = new ClientStudentHistory();

        Assert.Null(history.WasAsked(5, Subject.English));
        Assert.False(history.Attended(5, Subject.English));
    }
}
