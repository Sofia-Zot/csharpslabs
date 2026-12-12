using System;
using System.Collections.Generic;
using System.Linq;
using SkipMaster.Domain;

namespace SkipMaster.Simulation;

public sealed class SemesterRunner : ISemesterRunner
{
    private readonly IDayGenerator _dayGenerator;
    private readonly IReadOnlyList<Teacher> _teachers;
    private readonly ISkipStrategy _strategy;
    private readonly IStudentHistory _history;
    private YesterdayInfo _yesterday;
    private IReadOnlyList<SubjectOutcome>? _lastDayOutcomes;
    private int _daysCompleted;

    public SemesterRunner(
        IDayGenerator dayGenerator,
        TeacherProvider teacherProvider,
        ISkipStrategy strategy,
        IStudentHistory history)
    {
        _dayGenerator = dayGenerator;
        _teachers = teacherProvider.Teachers;
        _strategy = strategy;
        _history = history;

        // день 1 -> вчера никого не спрашивали
        _yesterday = YesterdayInfo.AllNotAsked();
        CurrentDay = 1;
    }

    public int CurrentDay { get; private set; }

    public int TotalPleasure { get; private set; }

    public bool Exploded { get; private set; }

    public double AveragePerDay => _daysCompleted == 0 ? 0 : TotalPleasure / (double)_daysCompleted;

    public DayOutcome? MakeStep()
    {
        if (Exploded)
        {
            return null;
        }

        (DayOutcome outcome, _yesterday) = _dayGenerator.RunDay(
            CurrentDay, _teachers, _strategy, _history, _yesterday);
        _lastDayOutcomes = outcome.Subjects;

        _daysCompleted++;

        if (outcome.Exploded)
        {
            // вылет -> обнуляем накопленное и останавливаемся
            TotalPleasure = 0;
            Exploded = true;
        }
        else
        {
            TotalPleasure += outcome.Pleasure;
        }

        CurrentDay++;
        return outcome;
    }

    public SessionSnapshot CreateSnapshot()
    {
        return new SessionSnapshot
        {
            CurrentDay = CurrentDay,
            TotalPleasure = TotalPleasure,
            Exploded = Exploded,
            YesterdayAsked = _lastDayOutcomes != null
                ? _lastDayOutcomes.ToDictionary(outcome => outcome.Subject, outcome => outcome.Asked)
                : Enum.GetValues<Subject>()
                    .ToDictionary(subject => subject, subject => _yesterday.WasAsked(subject)),
            YesterdayAttended = _lastDayOutcomes != null
                ? _lastDayOutcomes.ToDictionary(outcome => outcome.Subject, outcome => outcome.Attended)
                : new Dictionary<Subject, bool>(),
            Rules = _teachers.Select(teacher => teacher.DescribeRule()).ToArray(),
        };
    }

    public static SemesterRunner FromSnapshot(
        SessionSnapshot snapshot,
        IDayGenerator dayGenerator,
        ISkipStrategy strategy,
        IStudentHistory history)
    {
        var runner = new SemesterRunner(
            dayGenerator,
            TeacherProvider.FromRules(snapshot.Rules),
            strategy,
            history);

        runner.CurrentDay = snapshot.CurrentDay;
        runner.TotalPleasure = snapshot.TotalPleasure;
        runner.Exploded = snapshot.Exploded;
        runner._daysCompleted = Math.Max(0, snapshot.CurrentDay - 1);
        runner._yesterday = snapshot.YesterdayAsked.Count > 0
            ? YesterdayInfo.FromAsked(snapshot.YesterdayAsked)
            : YesterdayInfo.AllNotAsked();

        // "вчера" -> локальная история наблюдений, чтобы стратегия после Continue видела корректный последний день;
        // прогуленные пары записываются без исхода - студент его не наблюдал
        foreach (var pair in snapshot.YesterdayAsked)
        {
            bool attended = !snapshot.YesterdayAttended.TryGetValue(pair.Key, out bool wasAttended) || wasAttended;
            history.Record(snapshot.CurrentDay - 1, pair.Key, attended, attended && pair.Value);
        }

        return runner;
    }
}
