using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.Simulation;

namespace SkipMaster.Host;

/// <summary>
/// Фоновый цикл: день -> сохранение -> лог -> пауза; стоп по Ctrl+C или при вылете.
/// </summary>
public sealed class SemesterHostedService : BackgroundService
{
    private readonly SessionBootstrapper _bootstrapper;
    private readonly ISemesterStore _store;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly int _dayDelayMilliseconds;
    private readonly ILogger<SemesterHostedService> _logger;

    public SemesterHostedService(
        SessionBootstrapper bootstrapper,
        ISemesterStore store,
        IHostApplicationLifetime lifetime,
        IOptions<SimulationOptions> options,
        ILogger<SemesterHostedService> logger)
    {
        _bootstrapper = bootstrapper;
        _store = store;
        _lifetime = lifetime;
        _dayDelayMilliseconds = options.Value.DayDelayMilliseconds;
        _logger = logger;

        if (_dayDelayMilliseconds < 0)
        {
            throw new ArgumentException("Задержка дня (DayDelayMilliseconds) не может быть отрицательной");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ISemesterRunner semesterRunner = await _bootstrapper.PrepareAsync();

        while (!stoppingToken.IsCancellationRequested && !semesterRunner.Exploded)
        {
            int day = semesterRunner.CurrentDay;
            semesterRunner.MakeStep();
            await _store.SaveAsync(semesterRunner.CreateSnapshot());

            if (semesterRunner.Exploded)
            {
                _logger.LogWarning(
                    "Студент вылетел на дне {Day}, удовольствие обнулено: общее {Total}, среднее {Average:F2}",
                    day,
                    semesterRunner.TotalPleasure,
                    semesterRunner.AveragePerDay);
                _lifetime.StopApplication();
                break;
            }

            _logger.LogInformation(
                "День {Day}: общее удовольствие {Total}, среднее {Average:F2}",
                day,
                semesterRunner.TotalPleasure,
                semesterRunner.AveragePerDay);

            await Task.Delay(_dayDelayMilliseconds, stoppingToken);
        }
    }
}
