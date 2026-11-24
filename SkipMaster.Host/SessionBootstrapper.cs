using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.Simulation;
using SkipMaster.Storage;

namespace SkipMaster.Host;

/// <summary>
/// Готовит семестр к запуску - новый или продолжение незавершенной сессии из базы.
/// </summary>
public sealed class SessionBootstrapper
{
    private const string ContinueMode = "Continue";

    private readonly IServiceProvider _services;
    private readonly SimulationOptions _options;
    private readonly ILogger<SessionBootstrapper> _logger;

    public SessionBootstrapper(
        IServiceProvider services,
        IOptions<SimulationOptions> options,
        ILogger<SessionBootstrapper> logger)
    {
        _services = services;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ISemesterRunner> PrepareAsync()
    {
        var context = _services.GetRequiredService<SkipMasterDbContext>();
        await context.Database.MigrateAsync();

        if (IsContinueMode())
        {
            var store = _services.GetRequiredService<ISemesterStore>();
            SessionSnapshot? snapshot = await store.LoadUnfinishedAsync();

            if (snapshot != null)
            {
                _logger.LogInformation(
                    "Продолжаем незавершенную сессию - день {Day}, удовольствие {Total}",
                    snapshot.CurrentDay,
                    snapshot.TotalPleasure);

                return SemesterRunner.FromSnapshot(
                    snapshot,
                    _services.GetRequiredService<IDayGenerator>(),
                    _services.GetRequiredService<ISkipStrategy>(),
                    _services.GetRequiredService<IStudentHistory>());
            }

            _logger.LogWarning("Незавершенной сессии в базе нет - начинаем новый семестр");
        }

        return _services.GetRequiredService<ISemesterRunner>();
    }

    private bool IsContinueMode()
    {
        return string.Equals(_options.SessionMode, ContinueMode, StringComparison.OrdinalIgnoreCase);
    }
}
