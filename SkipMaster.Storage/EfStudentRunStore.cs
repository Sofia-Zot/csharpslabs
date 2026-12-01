using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Domain;
using SkipMaster.Storage.Entities;

namespace SkipMaster.Storage;

/// <summary>
/// Хранилище прогонов клиента на EF Core - только таблицы student_runs, сессии лабы 4 не читает и не пишет.
/// </summary>
public sealed class EfStudentRunStore(SkipMasterDbContext context) : IStudentRunStore
{
    public async Task<int> CreateRunAsync()
    {
        var run = new StudentRunEntity { CurrentDay = 1 };
        context.StudentRuns.Add(run);
        await context.SaveChangesAsync();
        return run.Id;
    }

    public async Task<StudentRun?> LoadUnfinishedAsync()
    {
        StudentRunEntity? run = await context.StudentRuns
            .Include(r => r.Outcomes)
            .Where(r => !r.IsFinished)
            .OrderByDescending(r => r.Id)
            .FirstOrDefaultAsync();

        if (run == null)
        {
            return null;
        }

        int lastDay = run.CurrentDay - 1;
        return new StudentRun(
            run.Id,
            run.CurrentDay,
            run.TotalPleasure,
            run.Outcomes
                .Where(o => o.Day == lastDay)
                .OrderBy(o => (int)o.Subject)
                .Select(o => new RunOutcome(o.Day, o.Subject, o.Asked))
                .ToArray());
    }

    public async Task SaveDayAsync(
        int runId,
        int currentDay,
        int totalPleasure,
        bool exploded,
        IReadOnlyList<RunOutcome> outcomes)
    {
        StudentRunEntity run = await context.StudentRuns.FirstAsync(r => r.Id == runId);
        run.CurrentDay = currentDay;
        run.TotalPleasure = totalPleasure;
        run.Exploded = exploded;
        run.IsFinished = exploded;

        foreach (RunOutcome outcome in outcomes)
        {
            StudentRunOutcomeEntity? existing = await context.StudentRunOutcomes
                .FirstOrDefaultAsync(o => o.RunId == runId && o.Day == outcome.Day && o.Subject == outcome.Subject);
            if (existing == null)
            {
                context.StudentRunOutcomes.Add(new StudentRunOutcomeEntity
                {
                    RunId = runId,
                    Day = outcome.Day,
                    Subject = outcome.Subject,
                    Asked = outcome.Asked,
                });
            }
            else
            {
                existing.Asked = outcome.Asked;
            }
        }

        await context.SaveChangesAsync();
    }
}
