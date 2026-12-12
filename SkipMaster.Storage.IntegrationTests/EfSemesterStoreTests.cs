using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Domain;
using Testcontainers.PostgreSql;
using Xunit;

namespace SkipMaster.Storage.IntegrationTests;

/// <summary>
/// Каждый тест поднимает свой контейнер PostgreSQL и накатывает миграции - состояние между тестами не течет.
/// </summary>
public sealed class EfSemesterStoreTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17")
        .Build();

    private SkipMasterDbContext _context = null!;
    private EfSemesterStore _store = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        _context = new SkipMasterDbContext(options);
        await _context.Database.MigrateAsync();
        _store = new EfSemesterStore(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _container.DisposeAsync();
    }

    [Fact]
    public async Task SaveAsync_ThenLoadUnfinished_ReturnsIdenticalSnapshot()
    {
        SessionSnapshot snapshot = CreateSnapshot(day: 5, pleasure: 17);

        await _store.SaveAsync(snapshot);

        // второй контекст - чтобы прочитать именно из базы, а не из трекинга
        await using var readerContext = new SkipMasterDbContext(CreateOptions());
        var reader = new EfSemesterStore(readerContext);

        SessionSnapshot? loaded = await reader.LoadUnfinishedAsync();

        Assert.NotNull(loaded);
        Assert.Equal(snapshot.CurrentDay, loaded.CurrentDay);
        Assert.Equal(snapshot.TotalPleasure, loaded.TotalPleasure);
        Assert.Equal(snapshot.Exploded, loaded.Exploded);
        Assert.Equal(snapshot.YesterdayAsked, loaded.YesterdayAsked);
        Assert.Equal(snapshot.YesterdayAttended, loaded.YesterdayAttended);
        Assert.Equal(snapshot.Rules, loaded.Rules);
    }

    [Fact]
    public async Task SaveAsync_Twice_UpdatesSingleSession()
    {
        await _store.SaveAsync(CreateSnapshot(day: 1, pleasure: 3));
        await _store.SaveAsync(CreateSnapshot(day: 2, pleasure: 8));

        Assert.Equal(1, await _context.SemesterSessions.CountAsync());
        Assert.Equal(6, await _context.TeacherRules.CountAsync());

        SessionSnapshot? loaded = await _store.LoadUnfinishedAsync();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.CurrentDay);
        Assert.Equal(8, loaded.TotalPleasure);
    }

    [Fact]
    public async Task LoadUnfinished_NoSessions_ReturnsNull()
    {
        SessionSnapshot? loaded = await _store.LoadUnfinishedAsync();

        Assert.Null(loaded);
    }

    [Fact]
    public async Task SaveAsync_ExplodedSession_FinishesIt()
    {
        SessionSnapshot snapshot = CreateSnapshot(day: 7, pleasure: 0);

        await _store.SaveAsync(new SessionSnapshot
        {
            CurrentDay = snapshot.CurrentDay,
            TotalPleasure = 0,
            Exploded = true,
            YesterdayAsked = snapshot.YesterdayAsked,
            YesterdayAttended = snapshot.YesterdayAttended,
            Rules = snapshot.Rules,
        });

        Assert.Null(await _store.LoadUnfinishedAsync());
        Assert.Equal(1, await _context.SemesterSessions.CountAsync(s => s.IsFinished));
    }

    private DbContextOptions<SkipMasterDbContext> CreateOptions()
    {
        return new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;
    }

    private static SessionSnapshot CreateSnapshot(int day, int pleasure)
    {
        return new SessionSnapshot
        {
            CurrentDay = day,
            TotalPleasure = pleasure,
            Exploded = false,
            YesterdayAsked = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.LinearAlgebra] = false,
                [Subject.DiscreteMath] = true,
                [Subject.Programming] = false,
                [Subject.Physics] = true,
                [Subject.English] = false,
            },
            YesterdayAttended = new Dictionary<Subject, bool>
            {
                [Subject.Calculus] = true,
                [Subject.LinearAlgebra] = true,
                [Subject.DiscreteMath] = false,
                [Subject.Programming] = true,
                [Subject.Physics] = true,
                [Subject.English] = false,
            },
            Rules = new AskRuleDescription[]
            {
                new(Subject.Calculus, AskRuleKind.Random),
                new(Subject.LinearAlgebra, AskRuleKind.DependOnSubject, Subject.Physics),
                new(Subject.DiscreteMath, AskRuleKind.XorSubjects, Subject.Calculus, Subject.English),
                new(Subject.Programming, AskRuleKind.Random),
                new(Subject.Physics, AskRuleKind.DependOnSubject, Subject.Programming),
                new(Subject.English, AskRuleKind.XorSubjects, Subject.LinearAlgebra, Subject.DiscreteMath),
            },
        };
    }
}
