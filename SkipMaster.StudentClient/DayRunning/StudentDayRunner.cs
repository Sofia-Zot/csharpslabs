using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Teachers;

namespace SkipMaster.StudentClient.DayRunning;

/// <summary>
/// Один учебный день по шагам - план стратегии, опросы преподавателей по http, удовольствие, вылет.
/// Исходы всех пар возвращаются для student_runs (в «вчера» лабы 4 прогуленная пара = не спросили);
/// писателем в Сервис Истории является преподаватель - студент в Историю не пишет.
/// </summary>
public sealed class StudentDayRunner(
    ITeacherClient teachers,
    ISkipStrategy strategy,
    IStudentHistory history)
{
    private const int PleasurePerSkip = 1;

    private const int PleasurePerPie = 1;

    private int _daysCompleted;

    public int CurrentDay { get; private set; } = 1;

    public int TotalPleasure { get; private set; }

    public bool Exploded { get; private set; }

    // посещенные предметы последнего прожитого шага - для маркера закрытия дня
    public IReadOnlyList<Subject> LastStepAttendedSubjects { get; private set; } = Array.Empty<Subject>();

    public double AveragePerDay => _daysCompleted == 0 ? 0 : TotalPleasure / (double)_daysCompleted;

    public void Restore(SessionProgress progress)
    {
        CurrentDay = progress.CurrentDay;
        TotalPleasure = progress.TotalPleasure;
        _daysCompleted = Math.Max(0, progress.CurrentDay - 1);
    }

    public async Task<IReadOnlyList<RunOutcome>> MakeStepAsync(CancellationToken cancellationToken)
    {
        if (Exploded)
        {
            return Array.Empty<RunOutcome>();
        }

        Subject[] subjects = Enum.GetValues<Subject>();
        bool[] plan = strategy.DecideDay(CurrentDay, history);

        if (plan.Length != subjects.Length)
        {
            throw new ArgumentException(
                $"Стратегия вернула план на {plan.Length} пар, а преподавателей {subjects.Length}");
        }

        int pleasure = 0;
        bool exploded = false;
        var outcomes = new List<RunOutcome>(subjects.Length);
        var attendedSubjects = new List<Subject>();

        for (int i = 0; i < subjects.Length; i++)
        {
            Subject subject = subjects[i];
            bool attended = plan[i];
            bool asked = await teachers.AskAsync(subject, CurrentDay, attended, cancellationToken);

            if (attended)
            {
                attendedSubjects.Add(subject);
            }
            else
            {
                pleasure += PleasurePerSkip;

                if (asked)
                {
                    // прогулял и спросили -> вылет
                    exploded = true;
                }
            }
            // в student_runs - все шесть пар: посещенные с фактическим исходом, прогуленная = не спросили
            outcomes.Add(new RunOutcome(CurrentDay, subject, attended && asked));

            history.Record(CurrentDay, subject, attended, asked);
        }

        // пирожок едим даже в день вылета
        pleasure += PleasurePerPie;
        _daysCompleted++;
        LastStepAttendedSubjects = attendedSubjects;

        if (exploded)
        {
            // вылет -> обнуляем накопленное и останавливаемся
            TotalPleasure = 0;
            Exploded = true;
        }
        else
        {
            TotalPleasure += pleasure;
        }

        CurrentDay++;
        return outcomes;
    }
}
