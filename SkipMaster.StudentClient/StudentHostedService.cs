using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.StudentClient.DayRunning;
using SkipMaster.StudentClient.Orchestration;
using SkipMaster.StudentClient.Readiness;
using SkipMaster.StudentClient.Startup;

namespace SkipMaster.StudentClient;

/// <summary>
/// Фоновый цикл студента - сервисы, ожидание готовности, дни по http, сохранение прогресса.
/// </summary>
public class StudentHostedService : BackgroundService
{
    private readonly SessionStartupState _startup;
    private readonly StudentOptions _options;
    private readonly ServiceOrchestrator _orchestrator;
    private readonly ServiceReadinessWaiter _readiness;
    private readonly ISemesterStore _store;
    private readonly StudentDayRunner _runner;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<StudentHostedService> _logger;

    public StudentHostedService(
        SessionStartupState startup,
        IOptions<StudentOptions> options,
        ServiceOrchestrator orchestrator,
        ServiceReadinessWaiter readiness,
        ISemesterStore store,
        StudentDayRunner runner,
        IHostApplicationLifetime lifetime,
        ILogger<StudentHostedService> logger)
    {
        _startup = startup;
        _options = options.Value;
        _orchestrator = orchestrator;
        _readiness = readiness;
        _store = store;
        _runner = runner;
        _lifetime = lifetime;
        _logger = logger;

        if (_options.DayDelayMilliseconds < 0)
        {
            throw new ArgumentException("Задержка дня (DayDelayMilliseconds) не может быть отрицательной");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (!await PrepareServicesAsync(stoppingToken))
            {
                _lifetime.StopApplication();
                return;
            }

            if (_startup.ContinueSession)
            {
                await RestoreSessionAsync();
            }

            await RunDaysAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // штатная остановка по Ctrl+C - статистика печатается в finally
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("Сервис недоступен: {Message}", exception.Message);
        }
        catch (Exception exception)
        {
            _logger.LogError("Остановка: {Message}", exception.Message);
        }
        finally
        {
            await _orchestrator.StopAsync();
            PrintSummary();
            _lifetime.StopApplication();
        }
    }

    private async Task<bool> PrepareServicesAsync(CancellationToken cancellationToken)
    {
        if (_options.Orchestration.Enabled)
        {
            await _orchestrator.StartAsync(cancellationToken);
        }

        return await _readiness.WaitAllTeachersAsync(cancellationToken);
    }

    private async Task RestoreSessionAsync()
    {
        SessionProgress? progress = await _store.LoadUnfinishedProgressAsync();

        if (progress == null)
        {
            _logger.LogWarning("Незавершённой сессии в базе нет - начинаем новый семестр");
            return;
        }

        _runner.Restore(progress);
        _logger.LogInformation(
            "Продолжаем незавершённую сессию - день {Day}, удовольствие {Total}",
            progress.CurrentDay,
            progress.TotalPleasure);
    }

    private async Task RunDaysAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && !_runner.Exploded)
        {
            int day = _runner.CurrentDay;
            await _runner.MakeStepAsync(cancellationToken);
            await _store.SaveProgressAsync(_runner.CurrentDay, _runner.TotalPleasure, _runner.Exploded);

            if (_runner.Exploded)
            {
                _logger.LogWarning(
                    "Студент вылетел на дне {Day}, удовольствие обнулено: общее {Total}, среднее {Average:F2}",
                    day,
                    _runner.TotalPleasure,
                    _runner.AveragePerDay);
                _lifetime.StopApplication();
                break;
            }

            _logger.LogInformation(
                "День {Day}: общее удовольствие {Total}, среднее {Average:F2}",
                day,
                _runner.TotalPleasure,
                _runner.AveragePerDay);

            await Task.Delay(_options.DayDelayMilliseconds, cancellationToken);
        }
    }

    private void PrintSummary()
    {
        Console.WriteLine(
            "Итоги: прожито дней {0}, общее удовольствие {1}, среднее {2:F2}",
            _runner.CurrentDay - 1,
            _runner.TotalPleasure,
            _runner.AveragePerDay);
    }
}
