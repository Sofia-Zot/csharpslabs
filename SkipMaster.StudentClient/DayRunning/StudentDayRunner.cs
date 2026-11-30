using System;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Teachers;

namespace SkipMaster.StudentClient.DayRunning;

/// <summary>
/// Один учебный день по шагам - план стратегии, опросы преподавателей по http, удовольствие, вылет.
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

    public double AveragePerDay => _daysCompleted == 0 ? 0 : TotalPleasure / (double)_daysCompleted;

    public void Restore(SessionProgress progress)
    {
        CurrentDay = progress.CurrentDay;
        TotalPleasure = progress.TotalPleasure;
        _daysCompleted = Math.Max(0, progress.CurrentDay - 1);
    }

    public async Task MakeStepAsync(CancellationToken cancellationToken)
    {
        if (Exploded)
        {
            return;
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

        for (int i = 0; i < subjects.Length; i++)
        {
            Subject subject = subjects[i];
            bool attended = plan[i];
            bool asked = await teachers.AskAsync(subject, CurrentDay, attended, cancellationToken);

            if (!attended)
            {
                pleasure += PleasurePerSkip;

                if (asked)
                {
                    // прогулял и спросили -> вылет
                    exploded = true;
                }
            }

            history.Record(CurrentDay, subject, attended, asked);
        }

        // пирожок едим даже в день вылета
        pleasure += PleasurePerPie;
        _daysCompleted++;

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
    }
}
