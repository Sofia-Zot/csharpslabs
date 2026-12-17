using System;
using System.Collections.Generic;
using SkipMaster.Domain;
using SkipMaster.Strategies;
using Xunit;

namespace SkipMaster.Tests;

public class BayesTerminalStrategyTests
{
    [Fact]
    public void DecideDay_FirstDay_AttendsAllByPrior()
    {
        var strategy = new BayesTerminalStrategy();
        var history = new StubHistory();

        bool[] plan = strategy.DecideDay(1, history);

        Assert.Equal(6, plan.Length);
        Assert.All(plan, attend => Assert.True(attend));
    }

    [Fact]
    public void DecideDay_AlwaysAskedSubject_NeverSkipped()
    {
        var strategy = new BayesTerminalStrategy();
        var history = new StubHistory();

        // 99 дней: все посещены; Physics спрашивают каждый день при «вчера» с её единственным битом;
        // гипотезы Physics умирают в первый же день (риск 0,5), остальные предметы стабильно безопасны
        for (int day = 1; day < 100; day++)
        {
            foreach (Subject subject in Enum.GetValues<Subject>())
            {
                history.Record(day, subject, attended: true, asked: subject == Subject.Physics);
            }
        }

        for (int day = 1; day <= 100; day++)
        {
            bool[] plan = strategy.DecideDay(day, history);
            Assert.True(plan[(int)Subject.Physics]);
        }
    }

    [Fact]
    public void DecideDay_NeverAskedSubject_SkippedAfterHistoryAccumulates()
    {
        var strategy = new BayesTerminalStrategy();
        var history = new StubHistory();

        // семь дней: все посещены; English не спрашивают никогда (бит 0), остальных спрашивают (бит 1);
        // к 8-му дню вес Random гипотезы мелок, риск English минимален - её прогуливают
        for (int day = 1; day <= 7; day++)
        {
            foreach (Subject subject in Enum.GetValues<Subject>())
            {
                history.Record(day, subject, attended: true, asked: subject != Subject.English);
            }
        }

        // вызов сразу для 8-го дня идёт по пути полной переоценки состояния
        bool[] plan = strategy.DecideDay(8, history);

        Assert.False(plan[(int)Subject.English]);
    }

    [Fact]
    public void DecideDay_SurvivedSkip_ReadsAsNotAskedLikeObservedFalse()
    {
        // день 2: в одной истории Physics посещена и не спросили, в другой - прогулена и выжили;
        // наблюдаемый исход одинаковый (false) - решения должны совпасть
        StubHistory attendedHistory = CreateBaseHistory();
        attendedHistory.Record(2, Subject.Physics, attended: true, asked: false);

        StubHistory skippedHistory = CreateBaseHistory();
        skippedHistory.Record(2, Subject.Physics, attended: false, asked: false);

        var first = new BayesTerminalStrategy();
        var second = new BayesTerminalStrategy();
        bool[] planFromAttended = first.DecideDay(3, attendedHistory);
        bool[] planFromSkipped = second.DecideDay(3, skippedHistory);

        Assert.Equal(planFromAttended, planFromSkipped);
    }

    [Fact]
    public void DecideDay_AskedOutcome_ChangesPlan()
    {
        // тот же стек истории, но в последний день English в одном случае спросили, в другом - нет:
        // выжившие гипотезы и риск English меняются кардинально, набор прогулов - тоже
        StubHistory notAsked = new StubHistory();
        StubHistory asked = new StubHistory();
        for (int day = 1; day <= 6; day++)
        {
            foreach (Subject subject in Enum.GetValues<Subject>())
            {
                notAsked.Record(day, subject, attended: true, asked: subject != Subject.English);
                asked.Record(day, subject, attended: true, asked: subject != Subject.English);
            }
        }

        notAsked.Record(7, Subject.English, attended: true, asked: false);
        asked.Record(7, Subject.English, attended: true, asked: true);
        foreach (Subject subject in Enum.GetValues<Subject>())
        {
            if (subject != Subject.English)
            {
                notAsked.Record(7, subject, attended: true, asked: true);
                asked.Record(7, subject, attended: true, asked: true);
            }
        }

        var first = new BayesTerminalStrategy();
        var second = new BayesTerminalStrategy();
        bool[] planNotAsked = first.DecideDay(8, notAsked);
        bool[] planAsked = second.DecideDay(8, asked);

        Assert.NotEqual(planNotAsked, planAsked);
    }

    [Fact]
    public void DecideDay_RepeatedRuns_IdenticalPlans()
    {
        var history = new StubHistory();
        var random = new Random(42);
        for (int day = 1; day <= 10; day++)
        {
            foreach (Subject subject in Enum.GetValues<Subject>())
            {
                bool attended = random.Next(2) == 0;
                history.Record(day, subject, attended, asked: attended && random.Next(2) == 0);
            }
        }

        var first = new BayesTerminalStrategy();
        var second = new BayesTerminalStrategy();
        for (int day = 1; day <= 10; day++)
        {
            Assert.Equal(first.DecideDay(day, history), second.DecideDay(day, history));
        }
    }

    [Fact]
    public void DecideDay_LastDay_ReturnsValidPlan()
    {
        var strategy = new BayesTerminalStrategy();
        var history = new StubHistory();
        for (int day = 1; day < 100; day++)
        {
            foreach (Subject subject in Enum.GetValues<Subject>())
            {
                history.Record(day, subject, attended: true, asked: false);
            }
        }

        bool[] plan = strategy.DecideDay(100, history);

        Assert.Equal(6, plan.Length);
    }

    [Fact]
    public void DecideDay_DayOutOfRange_Throws()
    {
        var strategy = new BayesTerminalStrategy();
        Assert.Throws<ArgumentOutOfRangeException>(() => strategy.DecideDay(0, new StubHistory()));
        Assert.Throws<ArgumentOutOfRangeException>(() => strategy.DecideDay(101, new StubHistory()));
    }

    private static StubHistory CreateBaseHistory()
    {
        var history = new StubHistory();
        foreach (Subject subject in Enum.GetValues<Subject>())
        {
            history.Record(1, subject, attended: true, asked: false);
        }

        return history;
    }

    private sealed class StubHistory : IReadOnlyStudentHistory
    {
        private readonly Dictionary<(int Day, Subject Subject), (bool Attended, bool Asked)> _records = new();

        public void Record(int day, Subject subject, bool attended, bool asked)
        {
            _records[(day, subject)] = (attended, asked);
        }

        public bool Attended(int day, Subject subject)
        {
            return _records.TryGetValue((day, subject), out var record) && record.Attended;
        }

        public bool? WasAsked(int day, Subject subject)
        {
            return _records.TryGetValue((day, subject), out var record) && record.Attended
                ? record.Asked
                : null;
        }
    }
}
