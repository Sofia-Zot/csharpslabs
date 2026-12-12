using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Domain;
using SkipMaster.Storage.Entities;
using Testcontainers.PostgreSql;
using Xunit;

namespace SkipMaster.Storage.IntegrationTests;

/// <summary>
/// Каждый тест поднимает свой контейнер PostgreSQL и накатывает миграции - состояние между тестами не течет.
/// </summary>
public sealed class EfStudentRunStoreTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17")
        .Build();

    private SkipMasterDbContext _context = null!;
    private EfStudentRunStore _store = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        _context = new SkipMasterDbContext(options);
        await _context.Database.MigrateAsync();
        _store = new EfStudentRunStore(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _container.DisposeAsync();
    }

    [Fact]
    public async Task CreateRun_SaveDay_ThenLoadUnfinished_ReturnsProgressAndLastDayOutcomes()
    {
        int runId = await _store.CreateRunAsync();

        await _store.SaveDayAsync(runId, currentDay: 2, totalPleasure: 3, exploded: false, CreateOutcomes(day: 1));

        // второй контекст - чтобы прочитать именно из базы, а не из трекинга
        await using var readerContext = new SkipMasterDbContext(CreateOptions());
        var reader = new EfStudentRunStore(readerContext);

        StudentRun? loaded = await reader.LoadUnfinishedAsync();

        Assert.NotNull(loaded);
        Assert.Equal(runId, loaded.Id);
        Assert.Equal(2, loaded.CurrentDay);
        Assert.Equal(3, loaded.TotalPleasure);
        Assert.Equal(6, loaded.LastDayOutcomes.Count);
        Assert.Equal(1, loaded.LastDayOutcomes[0].Day);
        Assert.Equal(Subject.Calculus, loaded.LastDayOutcomes[0].Subject);
    }

    [Fact]
    public async Task CreateRun_WithUnfinishedRun_KeepsOldRowUntouched()
    {
        int oldRunId = await _store.CreateRunAsync();
        await _store.SaveDayAsync(oldRunId, currentDay: 4, totalPleasure: 9, exploded: false, CreateOutcomes(day: 3));

        // новый семестр при живой незавершенной сессии - старая строка не трогается
        int newRunId = await _store.CreateRunAsync();
        Assert.NotEqual(oldRunId, newRunId);

        StudentRunEntity? oldRun = await _context.StudentRuns.FindAsync(oldRunId);
        Assert.NotNull(oldRun);
        Assert.Equal(4, oldRun.CurrentDay);
        Assert.Equal(9, oldRun.TotalPleasure);
        Assert.False(oldRun.IsFinished);

        // завершили новый прогон - незавершенным остается старый
        await _store.SaveDayAsync(newRunId, currentDay: 2, totalPleasure: 0, exploded: true, CreateOutcomes(day: 1));

        StudentRun? loaded = await _store.LoadUnfinishedAsync();
        Assert.NotNull(loaded);
        Assert.Equal(oldRunId, loaded.Id);
        Assert.Equal(2, await _context.StudentRuns.CountAsync());
    }

    [Fact]
    public async Task LoadUnfinished_Lab4SessionRow_ignoresIt()
    {
        // строка формата лабы 4 в semester_sessions клиента незаметна
        _context.SemesterSessions.Add(new SemesterSessionEntity { CurrentDay = 3 });
        await _context.SaveChangesAsync();

        Assert.Null(await _store.LoadUnfinishedAsync());
    }

    [Fact]
    public async Task RemoveRun_CascadesToItsOutcomes()
    {
        int runId = await _store.CreateRunAsync();
        await _store.SaveDayAsync(runId, currentDay: 2, totalPleasure: 3, exploded: false, CreateOutcomes(day: 1));
        await _store.SaveDayAsync(runId, currentDay: 3, totalPleasure: 5, exploded: true, CreateOutcomes(day: 2));

        _context.StudentRuns.Remove((await _context.StudentRuns.FindAsync(runId))!);
        await _context.SaveChangesAsync();

        Assert.Equal(0, await _context.StudentRuns.CountAsync());
        Assert.Equal(0, await _context.StudentRunOutcomes.CountAsync());
    }

    [Fact]
    public async Task SaveDayAsync_TwiceForSameDay_KeepsSingleOutcomePerSubject()
    {
        int runId = await _store.CreateRunAsync();

        await _store.SaveDayAsync(runId, currentDay: 2, totalPleasure: 3, exploded: false, CreateOutcomes(day: 1));
        await _store.SaveDayAsync(runId, currentDay: 2, totalPleasure: 4, exploded: false, CreateOutcomes(day: 1));

        Assert.Equal(6, await _context.StudentRunOutcomes.CountAsync());
        Assert.Equal(6, await _context.StudentRunOutcomes
            .Where(o => o.RunId == runId && o.Day == 1)
            .CountAsync());
        Assert.Equal(4, (await _context.StudentRuns.FindAsync(runId))!.TotalPleasure);
    }

    private DbContextOptions<SkipMasterDbContext> CreateOptions()
    {
        return new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;
    }

    private static IReadOnlyList<RunOutcome> CreateOutcomes(int day)
    {
        return System.Enum.GetValues<Subject>()
            .Select((subject, index) => new RunOutcome(day, subject, Asked: index % 2 == 0))
            .ToArray();
    }
}
