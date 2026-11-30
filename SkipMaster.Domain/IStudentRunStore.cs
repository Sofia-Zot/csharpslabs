using System.Collections.Generic;
using System.Threading.Tasks;

namespace SkipMaster.Domain;

/// <summary>
/// Хранилище прогресса клиента студента - таблица student_runs, не пересекается с semester_sessions лабы 4.
/// </summary>
public interface IStudentRunStore
{
    // новая строка прогона; ранее созданные незавершённые строки не трогает
    Task<int> CreateRunAsync();

    // null - незавершённого прогона нет
    Task<StudentRun?> LoadUnfinishedAsync();

    // фиксирует прогресс после дня и дополняет прогон исходами этого дня (upsert по день+предмет)
    Task SaveDayAsync(
        int runId,
        int currentDay,
        int totalPleasure,
        bool exploded,
        IReadOnlyList<RunOutcome> outcomes);
}
