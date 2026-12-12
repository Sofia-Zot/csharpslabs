using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;

namespace SkipMaster.StudentClient.Orchestration;

/// <summary>
/// Поднимает Историю и шестерых преподавателей как дочерние процессы - для запуска хватает одной кнопки.
/// </summary>
public sealed class ServiceOrchestrator : IAsyncDisposable
{
    private const int FirstTeacherPort = 5111;

    private const int RuleSeedBase = 101;

    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly StudentOptions _options;
    private readonly ILogger<ServiceOrchestrator> _logger;
    private readonly List<Process> _processes = new();
    private readonly List<StreamWriter> _logWriters = new();

    public ServiceOrchestrator(IOptions<StudentOptions> options, ILogger<ServiceOrchestrator> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task EnsureInfrastructureAsync(CancellationToken cancellationToken)
    {
        string solutionRoot = FindSolutionRoot();

        // одна кнопка Run: инфраструктура (PostgreSQL, RabbitMQ) поднимается сама, если не работает
        var infrastructure = new InfrastructureStarter(solutionRoot, _logger);
        await infrastructure.EnsureAsync(cancellationToken);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        string solutionRoot = FindSolutionRoot();

        string historyProject = Path.Combine(
            solutionRoot, "SkipMaster.HistoryService", "SkipMaster.HistoryService.csproj");
        string teacherProject = Path.Combine(
            solutionRoot, "SkipMaster.TeacherService", "SkipMaster.TeacherService.csproj");

        _logger.LogInformation("Собираю сервисы...");
        // сборки идут последовательно - параллельные сборки конфликтуют за выходные файлы
        await RunDotnetAsync($"build \"{historyProject}\"", solutionRoot, cancellationToken);
        await RunDotnetAsync($"build \"{teacherProject}\"", solutionRoot, cancellationToken);

        // запускаем собранные dll - dotnet run подмешал бы переменные окружения из launchSettings
        string historyApp = Path.Combine(
            solutionRoot, "SkipMaster.HistoryService", "bin", "Debug", "net10.0", "SkipMaster.HistoryService.dll");
        string teacherApp = Path.Combine(
            solutionRoot, "SkipMaster.TeacherService", "bin", "Debug", "net10.0", "SkipMaster.TeacherService.dll");

        StartService(historyApp, solutionRoot, "history", _options.HistoryServiceUrl, null);
        foreach (Subject subject in Enum.GetValues<Subject>())
        {
            int port = FirstTeacherPort + (int)subject;
            StartService(teacherApp, solutionRoot, $"teacher-{(int)subject}", $"http://localhost:{port}", subject);
        }

        _logger.LogInformation("Сервисы запущены, жду готовности Сервиса Истории...");
        await WaitHistoryAsync(cancellationToken);
    }

    public async Task StopAsync()
    {
        foreach (Process process in _processes)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // процесс уже завершился
            }
        }

        foreach (Process process in _processes)
        {
            try
            {
                process.WaitForExit(milliseconds: 5000);
            }
            catch (InvalidOperationException)
            {
                // процесс уже завершился
            }
        }

        foreach (StreamWriter writer in _logWriters)
        {
            await writer.DisposeAsync();
        }

        _processes.Clear();
        _logWriters.Clear();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    private void StartService(
        string appPath, string solutionRoot, string logName, string url, Subject? subject)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = solutionRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(appPath);
        startInfo.ArgumentList.Add("--urls");
        startInfo.ArgumentList.Add(url);

        if (subject.HasValue)
        {
            startInfo.Environment["Teacher__Subject"] = subject.Value.ToString();
            startInfo.Environment["Teacher__RuleSeed"] = (RuleSeedBase + (int)subject.Value).ToString();
        }

        Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Не удалось запустить процесс для {logName}");

        StreamWriter writer = CreateLogWriter(solutionRoot, logName);
        _logWriters.Add(writer);
        _ = PumpAsync(process.StandardOutput, writer);
        _ = PumpAsync(process.StandardError, writer);
        _processes.Add(process);
    }

    private async Task WaitHistoryAsync(CancellationToken cancellationToken)
    {
        // сервисы живут на localhost - системный прокси не нужен
        var handler = new SocketsHttpHandler { UseProxy = false };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        DateTime deadline = DateTime.UtcNow + ReadinessTimeout;

        while (DateTime.UtcNow < deadline)
        {
            ThrowIfChildDied();

            try
            {
                HttpResponseMessage response = await http.GetAsync(
                    $"{_options.HistoryServiceUrl}/health", cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // сервис еще не поднялся - ждем
            }
            catch (TaskCanceledException)
            {
                // таймаут http-клиента - ждем
            }

            await Task.Delay(PollInterval, cancellationToken);
        }

        throw new InvalidOperationException("Сервис Истории не поднялся за 60 с - логи дочерних процессов в папке logs");
    }

    private void ThrowIfChildDied()
    {
        foreach (Process process in _processes)
        {
            if (process.HasExited && process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    "Дочерний процесс сервиса завершился с ошибкой - логи в папке logs");
            }
        }
    }

    private static async Task RunDotnetAsync(
        string arguments, string workingDirectory, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить dotnet");

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, errorTask);
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            string error = errorTask.Result.Trim();
            string tail = error.Length > 500 ? error[^500..] : error;
            throw new InvalidOperationException($"dotnet {arguments} завершился с кодом {process.ExitCode}: {tail}");
        }
    }

    private static async Task PumpAsync(StreamReader reader, StreamWriter writer)
    {
        try
        {
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                await writer.WriteLineAsync(line);
            }
        }
        catch (IOException)
        {
            // процесс завершился и поток закрылся
        }
    }

    private StreamWriter CreateLogWriter(string solutionRoot, string logName)
    {
        string logsDirectory = Path.Combine(solutionRoot, "logs");
        Directory.CreateDirectory(logsDirectory);
        string path = Path.Combine(logsDirectory, $"{DateTime.Now:yyyy-MM-dd_HHmmss}_{logName}.log");
        return new StreamWriter(path, append: true) { AutoFlush = true };
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SkipMaster.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден SkipMaster.sln - оркестрация работает только из дерева решения");
    }
}
