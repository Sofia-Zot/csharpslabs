using System;
using System.Collections.Generic;
using System.Linq;
using Moq;
using SkipMaster.Domain;
using SkipMaster.Domain.Rules;
using SkipMaster.Simulation;
using SkipMaster.Strategies;
using Xunit;

namespace SkipMaster.Tests;

public class SessionSnapshotTests
{
    [Fact]
    public void CreateSnapshot_AfterTwoDays_CapturesProgressAndRules()
    {
        var runner = CreateRunner(new DependOnSubjectRule(Subject.English), attendAll: true);

        runner.MakeStep();
        runner.MakeStep();

        SessionSnapshot snapshot = runner.CreateSnapshot();

        Assert.Equal(3, snapshot.CurrentDay);
        Assert.Equal(runner.TotalPleasure, snapshot.TotalPleasure);
        Assert.False(snapshot.Exploded);
        Assert.All(Enum.GetValues<Subject>(), subject => Assert.False(snapshot.YesterdayAsked[subject]));
        Assert.Equal(SimulationDefaults.SubjectsPerDay, snapshot.Rules.Count);
        Assert.Equal(Subject.Physics, snapshot.Rules[(int)Subject.Physics].Subject);
        Assert.All(snapshot.Rules, rule =>
        {
            Assert.Equal(AskRuleKind.DependOnSubject, rule.Kind);
            Assert.Equal(Subject.English, rule.SubjectA);
            Assert.Null(rule.SubjectB);
        });
    }

    [Fact]
    public void CreateSnapshot_MixedRules_KeepsAllParameters()
    {
        var rules = new Queue<IAskRule>(new IAskRule[]
        {
            new RandomAskRule(),
            new DependOnSubjectRule(Subject.Calculus),
            new XorSubjectsRule(Subject.Physics, Subject.English),
            new RandomAskRule(),
            new DependOnSubjectRule(Subject.Programming),
            new XorSubjectsRule(Subject.DiscreteMath, Subject.LinearAlgebra),
        });
        var ruleGenerator = new Mock<IAskRuleGenerator>();
        ruleGenerator.Setup(g => g.Generate()).Returns(() => rules.Dequeue());

        var runner = new SemesterRunner(
            new DayGenerator(FakeRandomSource.WithDoubles(0.9, 0.9)),
            new TeacherProvider(ruleGenerator.Object),
            Strategy(attendAll: true).Object,
            new InMemoryStudentHistory());

        runner.MakeStep();

        SessionSnapshot snapshot = runner.CreateSnapshot();

        Assert.Equal(AskRuleKind.Random, snapshot.Rules[0].Kind);
        Assert.Null(snapshot.Rules[0].SubjectA);
        Assert.Equal(Subject.Calculus, snapshot.Rules[1].SubjectA);
        Assert.Equal(AskRuleKind.XorSubjects, snapshot.Rules[2].Kind);
        Assert.Equal(Subject.Physics, snapshot.Rules[2].SubjectA);
        Assert.Equal(Subject.English, snapshot.Rules[2].SubjectB);
        Assert.Equal(Subject.Programming, snapshot.Rules[4].SubjectA);
        Assert.Equal(Subject.DiscreteMath, snapshot.Rules[5].SubjectA);
        Assert.Equal(Subject.LinearAlgebra, snapshot.Rules[5].SubjectB);
    }

    [Fact]
    public void FromSnapshot_RestoredYesterday_DrivesDependOnRules()
    {
        // пять преподов спрашивают, если вчера спросили по English, а по English - RandomAskRule
        var rules = new Queue<IAskRule>(Enumerable.Repeat<IAskRule>(new DependOnSubjectRule(Subject.English), 5)
            .Append(new RandomAskRule()));
        var ruleGenerator = new Mock<IAskRuleGenerator>();
        ruleGenerator.Setup(g => g.Generate()).Returns(() => rules.Dequeue());

        var runner = new SemesterRunner(
            new DayGenerator(FakeRandomSource.WithDoubles(0.1, 0.1, 0.9)),
            new TeacherProvider(ruleGenerator.Object),
            Strategy(attendAll: true).Object,
            new InMemoryStudentHistory());

        runner.MakeStep();
        runner.MakeStep();

        SessionSnapshot snapshot = runner.CreateSnapshot();

        // за два дня опросили всех: оба раза RandomAskRule по English дал "спросить"
        Assert.All(Enum.GetValues<Subject>(), subject => Assert.True(snapshot.YesterdayAsked[subject]));
        Assert.Equal(2, snapshot.TotalPleasure);

        // продолжение прогуливает - правила зависят от вчера, так что спросят и поймают вылет
        SemesterRunner restored = SemesterRunner.FromSnapshot(
            snapshot,
            new DayGenerator(FakeRandomSource.WithDoubles(0.9)),
            Strategy(attendAll: false).Object,
            new InMemoryStudentHistory());

        Assert.Equal(runner.CurrentDay, restored.CurrentDay);
        Assert.Equal(runner.TotalPleasure, restored.TotalPleasure);

        DayOutcome? outcome = restored.MakeStep();

        Assert.NotNull(outcome);
        Assert.True(outcome.Exploded);

        runner.MakeStep();

        Assert.False(runner.Exploded);
        Assert.Equal(3, runner.TotalPleasure);
    }

    [Fact]
    public void FromSnapshot_SkippedYesterday_KeepsPairUnvisitedInHistory()
    {
        // вчера: Calculus - посетил и спросили, Physics - посетил и не спросили, English - прогулял
        var snapshot = new SessionSnapshot
        {
            CurrentDay = 3,
            TotalPleasure = 2,
            YesterdayAsked = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.Physics] = false,
                [Subject.English] = false,
            },
            YesterdayAttended = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.Physics] = true,
                [Subject.English] = false,
            },
        };
        var history = new InMemoryStudentHistory();

        SemesterRunner.FromSnapshot(
            snapshot,
            new DayGenerator(FakeRandomSource.WithDoubles()),
            Strategy(attendAll: true).Object,
            history);

        Assert.True(history.WasAsked(2, Subject.Calculus));
        Assert.True(history.Attended(2, Subject.Physics));
        Assert.False(history.WasAsked(2, Subject.Physics));
        Assert.False(history.Attended(2, Subject.English));
        Assert.Null(history.WasAsked(2, Subject.English));
    }

    [Fact]
    public void FromSnapshot_RestoredStrategyPlan_MatchesContinuousRun()
    {
        // тот же "вчера" в снимке и в контрольной истории непрерывного прогона -
        // решение стратегии после Continue совпадает с решением без остановки
        var snapshot = new SessionSnapshot
        {
            CurrentDay = 3,
            TotalPleasure = 2,
            YesterdayAsked = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.Physics] = false,
                [Subject.English] = false,
            },
            YesterdayAttended = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.Physics] = true,
                [Subject.English] = false,
            },
        };
        var restoredHistory = new InMemoryStudentHistory();
        SemesterRunner.FromSnapshot(
            snapshot,
            new DayGenerator(FakeRandomSource.WithDoubles()),
            Strategy(attendAll: true).Object,
            restoredHistory);

        var continuousHistory = new InMemoryStudentHistory();
        continuousHistory.Record(2, Subject.Calculus, attended: true, asked: true);
        continuousHistory.Record(2, Subject.Physics, attended: true, asked: false);
        continuousHistory.Record(2, Subject.English, attended: false, asked: false);

        var strategy = new LastOutcomeStrategy();
        bool[] restoredPlan = strategy.DecideDay(3, restoredHistory);

        Assert.Equal(strategy.DecideDay(3, continuousHistory), restoredPlan);
        Assert.True(restoredPlan[(int)Subject.Calculus]);
        Assert.False(restoredPlan[(int)Subject.Physics]);

        // вчера прогулял -> последний посещённый день неизвестен -> идём, а не повторяем прогул
        Assert.True(restoredPlan[(int)Subject.English]);
    }

    [Fact]
    public void FromSnapshot_SameStrategyAndRandom_NextDayMatchesOriginal()
    {
        // одинаковые стратегия и очередь значений рандома ->
        // восстановленный из снимка раннер дает тот же исход дня, что и исходный
        var rules = new Queue<IAskRule>(Enumerable.Repeat<IAskRule>(new DependOnSubjectRule(Subject.English), 5)
            .Append(new RandomAskRule()));
        var ruleGenerator = new Mock<IAskRuleGenerator>();
        ruleGenerator.Setup(g => g.Generate()).Returns(() => rules.Dequeue());

        var random = FakeRandomSource.WithDoubles(0.4, 0.4, 0.4, 0.4);
        var runner = new SemesterRunner(
            new DayGenerator(random),
            new TeacherProvider(ruleGenerator.Object),
            Strategy(attendAll: true).Object,
            new InMemoryStudentHistory());

        runner.MakeStep();

        SessionSnapshot snapshot = runner.CreateSnapshot();

        SemesterRunner restored = SemesterRunner.FromSnapshot(
            snapshot,
            new DayGenerator(random),
            Strategy(attendAll: true).Object,
            new InMemoryStudentHistory());

        DayOutcome originalNext = runner.MakeStep()!;
        DayOutcome restoredNext = restored.MakeStep()!;

        Assert.Equal(originalNext.Exploded, restoredNext.Exploded);
        Assert.Equal(originalNext.Pleasure, restoredNext.Pleasure);
        Assert.Equal(originalNext.Subjects, restoredNext.Subjects);
    }

    [Fact]
    public void FromSnapshot_ExplodedSession_StaysStopped()
    {
        var doubles = Enumerable.Repeat(0.1, SimulationDefaults.SubjectsPerDay).ToArray();
        var runner = CreateRunner(new RandomAskRule(), attendAll: false, random: FakeRandomSource.WithDoubles(doubles));

        DayOutcome? outcome = runner.MakeStep();

        Assert.NotNull(outcome);
        Assert.True(outcome.Exploded);

        SessionSnapshot snapshot = runner.CreateSnapshot();

        Assert.True(snapshot.Exploded);
        Assert.Equal(0, snapshot.TotalPleasure);

        SemesterRunner restored = SemesterRunner.FromSnapshot(
            snapshot,
            new DayGenerator(FakeRandomSource.WithDoubles(doubles)),
            Strategy(attendAll: false).Object,
            new InMemoryStudentHistory());

        Assert.True(restored.Exploded);
        Assert.Equal(0, restored.TotalPleasure);

        int day = restored.CurrentDay;

        Assert.Null(restored.MakeStep());
        Assert.Equal(day, restored.CurrentDay);
    }

    private static SemesterRunner CreateRunner(IAskRule rule, bool attendAll, FakeRandomSource? random = null)
    {
        var ruleGenerator = new Mock<IAskRuleGenerator>();
        ruleGenerator.Setup(g => g.Generate()).Returns(rule);

        return new SemesterRunner(
            new DayGenerator(random ?? FakeRandomSource.WithInts()),
            new TeacherProvider(ruleGenerator.Object),
            Strategy(attendAll).Object,
            new InMemoryStudentHistory());
    }

    private static Mock<ISkipStrategy> Strategy(bool attendAll)
    {
        var plan = Enumerable.Repeat(attendAll, SimulationDefaults.SubjectsPerDay).ToArray();
        var strategy = new Mock<ISkipStrategy>();
        strategy.Setup(s => s.DecideDay(It.IsAny<int>(), It.IsAny<IReadOnlyStudentHistory>())).Returns(plan);
        return strategy;
    }
}
