using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.StudentClient.History;
using SkipMaster.StudentClient.Teachers;

namespace SkipMaster.StudentClient.DayRunning;

/// <summary>
/// Один учебный день по шагам - план стратегии, опросы преподавателей по http, удовольствие, вылет.
/// Исходы посещённых пар пишутся в Сервис Истории - преподаватели с правилами 2/3 видят корректное «вчера».
/// </summary>
public sealed class StudentDayRunner(
    ITeacherClient teachers,
    ISkipStrategy strategy,
    IStudentHistory history,
    IHistoryClient historyClient)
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
            else
            {
                // исход известен только на посещённых парах - его видят преподаватели с правилами 2/3 на следующий день
                var outcome = new RunOutcome(CurrentDay, subject, asked);
                outcomes.Add(outcome);
                await historyClient.RecordAsync(outcome, cancellationToken);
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
        return outcomes;
    }
}
