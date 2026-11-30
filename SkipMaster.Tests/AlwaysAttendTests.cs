using SkipMaster.Domain;
using SkipMaster.Simulation;
using SkipMaster.Strategies;
using Xunit;

namespace SkipMaster.Tests;

public class AlwaysAttendTests
{
    [Fact]
    public void DecideDay_AnyDayAndHistory_AttendsAllSubjects()
    {
        var strategy = new AlwaysAttend();
        var history = new InMemoryStudentHistory();

        bool[] plan = strategy.DecideDay(day: 10, history);

        Assert.Equal(6, plan.Length);
        Assert.All(plan, attend => Assert.True(attend));
    }
}
