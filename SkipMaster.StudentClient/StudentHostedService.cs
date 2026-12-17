using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Batch;
using SkipMaster.StudentClient.DayRunning;
using SkipMaster.StudentClient.History;
using SkipMaster.StudentClient.Orchestration;
using SkipMaster.StudentClient.Readiness;
using SkipMaster.StudentClient.Startup;

namespace SkipMaster.StudentClient;

/// <summary>
/// Фоновый цикл студента - сервисы, ожидание готовности, дни по http, барьер дня, сохранение прогресса в student_runs.
/// </summary>
public class StudentHostedService : BackgroundService
{
    private readonly SessionStartupState _startup;
    private readonly StudentOptions _options;
    private readonly ServiceOrchestrator _orchestrator;
    private readonly ServiceReadinessWaiter _readiness;
    private readonly DayReadinessWaiter _dayReadiness;
    private readonly ISchemaMigrator _schemaMigrator;
    private readonly IStudentRunStore _store;
    private readonly IHistoryClient _history;
    private readonly StudentDayRunner _runner;
    private readonly DayClosedPublisher _dayClosedPublisher;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<StudentHostedService> _logger;

    private int? _runId;

    public StudentHostedService(
        SessionStartupState startup,
        IOptions<StudentOptions> options,
        ServiceOrchestrator orchestrator,
        ServiceReadinessWaiter readiness,
        DayReadinessWaiter dayReadiness,
        ISchemaMigrator schemaMigrator,
        IStudentRunStore store,
        IHistoryClient history,
        StudentDayRunner runner,
        DayClosedPublisher dayClosedPublisher,
        IHostApplicationLifetime lifetime,
        ILogger<StudentHostedService> logger)
    {
        _startup = startup;
        _options = options.Value;
        _orchestrator = orchestrator;
        _readiness = readiness;
        _dayReadiness = dayReadiness;
        _schemaMigrator = schemaMigrator;
        _store = store;
        _history = history;
        _runner = runner;
        _dayClosedPublisher = dayClosedPublisher;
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
            // режим серии семестров: честный in-process прогон, инфраструктура лаб не нужна
            if (_startup.BatchSemesters.HasValue)
            {
                await BatchModeRunner.RunAsync(_startup.BatchSemesters.Value, _startup.BatchMasterSeed, stoppingToken);
                return;
            }

            // инфраструктура раньше миграций: схема накатывается только на поднятую базу
            if (_options.Orchestration.Enabled)
            {
                await _orchestrator.EnsureInfrastructureAsync(stoppingToken);
            }

            // сначала схема: чистая база накатывается автоматически, до любого обращения к хранилищу
            await _schemaMigrator.MigrateAsync(stoppingToken);

            if (!await PrepareServicesAsync(stoppingToken))
            {
                _lifetime.StopApplication();
                return;
            }

            await PrepareRunAsync(stoppingToken);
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
        catch (Exception exception) when (exception is NpgsqlException or SocketException or TimeoutException)
        {
            _logger.LogError(
                "Не удалось подключиться к базе данных - поднимите PostgreSQL (docker compose up -d) и попробуйте снова. Детали: {Message}",
                exception.Message);
        }
        catch (Exception exception)
        {
            _logger.LogError("Остановка: {Message}", exception.Message);
        }
        finally
        {
            await _orchestrator.StopAsync();
            if (!_startup.BatchSemesters.HasValue)
            {
                PrintSummary();
            }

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

    private async Task PrepareRunAsync(CancellationToken cancellationToken)
    {
        if (_startup.ContinueSession)
        {
            StudentRun? run = await _store.LoadUnfinishedAsync();

            if (run != null)
            {
                _runId = run.Id;
                _runner.Restore(new SessionProgress(run.CurrentDay, run.TotalPleasure));
                _logger.LogInformation(
                    "Продолжаем незавершённый прогон - день {Day}, удовольствие {Total}",
                    run.CurrentDay,
                    run.TotalPleasure);
                await SeedHistoryAsync(run.LastDayOutcomes, cancellationToken);
                return;
            }

            _logger.LogWarning("Незавершённого прогона в базе нет - начинаем новый семестр");
        }

        _runId = await _store.CreateRunAsync();
    }

    // преподаватели 2/3 должны увидеть корректное «вчера» в первый продолженный день
    private async Task SeedHistoryAsync(IReadOnlyList<RunOutcome> outcomes, CancellationToken cancellationToken)
    {
        if (outcomes.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Сидирую Сервис Истории исходами дня {Day}...", outcomes[0].Day);
        foreach (RunOutcome outcome in outcomes)
        {
            await _history.RecordAsync(outcome, cancellationToken);
        }
    }

    private async Task RunDaysAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && !_runner.Exploded)
        {
            int day = _runner.CurrentDay;

            // барьер дня: «вчера» гарантированно в Истории, только потом вызовы преподавателей
            if (day > 1 && !await _dayReadiness.WaitDayReadyAsync(day - 1, cancellationToken))
            {
                _lifetime.StopApplication();
                return;
            }

            IReadOnlyList<RunOutcome> outcomes = await _runner.MakeStepAsync(cancellationToken);
            await _store.SaveDayAsync(
                _runId ?? throw new InvalidOperationException("Прогон не создан"),
                _runner.CurrentDay,
                _runner.TotalPleasure,
                _runner.Exploded,
                outcomes);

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

            // день прожит полностью - закрываем его маркером; при вылете маркер не публикуется
            await _dayClosedPublisher.PublishAsync(day, _runner.LastStepAttendedSubjects, cancellationToken);
            _logger.LogInformation("День {Day} закрыт маркером в очереди", day);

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
