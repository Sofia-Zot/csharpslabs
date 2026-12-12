using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace SkipMaster.StudentClient.Orchestration;

/// <summary>
/// Поднимает инфраструктуру семестра через docker, если она недоступна: PostgreSQL (порт 5433)
/// и RabbitMQ (порт 5672). Docker Desktop при необходимости запускается сам. Вызывается только
/// в оркестрационном режиме - при compose-запуске контейнерами управляет docker compose.
/// </summary>
public sealed class InfrastructureStarter
{
    private const int PostgresPort = 5433;

    private const int RabbitMqPort = 5672;

    private static readonly TimeSpan WaitPortTimeout = TimeSpan.FromSeconds(120);

    private static readonly TimeSpan DockerStartTimeout = TimeSpan.FromSeconds(120);

    private static readonly string[] DefaultDockerDesktopPaths =
    {
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Docker", "Docker", "Docker Desktop.exe"),
    };

    private readonly string _solutionRoot;
    private readonly ILogger _logger;
    private readonly TimeSpan _portWaitTimeout;
    private readonly Func<int, CancellationToken, Task<bool>> _portOpen;
    private readonly Func<string, IReadOnlyList<string>, string?, CancellationToken, Task<(int Code, string Output)>> _runner;

    public InfrastructureStarter(string solutionRoot, ILogger logger)
        : this(solutionRoot, logger, IsPortOpenAsync, RunCommandAsync, DefaultDockerDesktopPaths, portWaitTimeout: null)
    {
    }

    // тестовый шов: подмена проверки портов, запуска команд, путей к Docker Desktop и таймаута ожидания
    internal InfrastructureStarter(
        string solutionRoot,
        ILogger logger,
        Func<int, CancellationToken, Task<bool>> portOpen,
        Func<string, IReadOnlyList<string>, string?, CancellationToken, Task<(int Code, string Output)>> runner,
        IReadOnlyList<string> dockerDesktopPaths,
        TimeSpan? portWaitTimeout = null)
    {
        _solutionRoot = solutionRoot;
        _logger = logger;
        _portOpen = portOpen;
        _runner = runner;
        _portWaitTimeout = portWaitTimeout ?? WaitPortTimeout;
        DockerDesktopPaths = dockerDesktopPaths;
    }

    private IReadOnlyList<string> DockerDesktopPaths { get; }

    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        await EnsurePostgresAsync(cancellationToken);
        await EnsureRabbitMqAsync(cancellationToken);
    }

    private async Task EnsurePostgresAsync(CancellationToken cancellationToken)
    {
        if (await _portOpen(PostgresPort, cancellationToken))
        {
            _logger.LogInformation("PostgreSQL уже доступен (порт {Port})", PostgresPort);
            return;
        }

        _logger.LogInformation("Поднимаю PostgreSQL (docker compose up -d)...");
        await EnsureDockerAsync(cancellationToken);

        (int code, string output) = await _runner(
            "docker",
            new[] { "ps", "-a", "--filter", "name=^/skipmaster-postgres$", "--format", "{{.Names}}" },
            null,
            cancellationToken);
        if (code != 0)
        {
            throw DockerCommandFailed("проверка контейнера postgres", code, output);
        }

        string[] dockerArgs = output.Contains("skipmaster-postgres")
            ? new[] { "start", "skipmaster-postgres" }
            : new[] { "compose", "up", "-d" };
        (code, output) = await _runner("docker", dockerArgs, _solutionRoot, cancellationToken);
        if (code != 0)
        {
            throw DockerCommandFailed("запуск PostgreSQL", code, output);
        }

        await WaitPortAsync(PostgresPort, "PostgreSQL", cancellationToken);
    }

    private async Task EnsureRabbitMqAsync(CancellationToken cancellationToken)
    {
        if (await _portOpen(RabbitMqPort, cancellationToken))
        {
            _logger.LogInformation("RabbitMQ уже доступен (порт {Port})", RabbitMqPort);
            return;
        }

        _logger.LogInformation("Поднимаю RabbitMQ (docker run rabbitmq:4)...");
        await EnsureDockerAsync(cancellationToken);

        (int code, string output) = await _runner(
            "docker",
            new[] { "ps", "-a", "--filter", "name=^/skipmaster-rabbitmq$", "--format", "{{.Names}}" },
            null,
            cancellationToken);
        if (code != 0)
        {
            throw DockerCommandFailed("проверка контейнера rabbitmq", code, output);
        }

        string[] dockerArgs = output.Contains("skipmaster-rabbitmq")
            ? new[] { "start", "skipmaster-rabbitmq" }
            : new[] { "run", "-d", "--name", "skipmaster-rabbitmq", "-p", "5672:5672", "rabbitmq:4" };
        (code, output) = await _runner("docker", dockerArgs, null, cancellationToken);
        if (code != 0)
        {
            throw DockerCommandFailed("запуск RabbitMQ", code, output);
        }

        await WaitPortAsync(RabbitMqPort, "RabbitMQ", cancellationToken);
    }

    private async Task EnsureDockerAsync(CancellationToken cancellationToken)
    {
        (int code, string _) = await _runner("docker", new[] { "info" }, null, cancellationToken);
        if (code == 0)
        {
            return;
        }

        foreach (string path in DockerDesktopPaths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            _logger.LogInformation("Запускаю Docker Desktop...");
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });

            var deadline = DateTime.UtcNow + DockerStartTimeout;
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
                (code, _) = await _runner("docker", new[] { "info" }, null, cancellationToken);
                if (code == 0)
                {
                    _logger.LogInformation("Docker Desktop запущен");
                    return;
                }
            }
        }

        throw new InvalidOperationException(
            "Docker недоступен: установите Docker Desktop (https://www.docker.com/products/docker-desktop/) " +
            "и повторите запуск");
    }

    private async Task WaitPortAsync(int port, string name, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + _portWaitTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await _portOpen(port, cancellationToken))
            {
                _logger.LogInformation("{Name} поднят (порт {Port})", name, port);
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        throw new InvalidOperationException(
            $"{name} не поднялся за {_portWaitTimeout.TotalSeconds:F0} с - проверьте docker (docker ps) и повторите запуск");
    }

    private static InvalidOperationException DockerCommandFailed(string what, int code, string output)
    {
        string tail = output.Length <= 400 ? output : output[^400..];
        return new InvalidOperationException($"Команда docker не удалась ({what}), код {code}: {tail}");
    }

    private static async Task<bool> IsPortOpenAsync(int port, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await client.ConnectAsync("127.0.0.1", port, timeout.Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static async Task<(int Code, string Output)> RunCommandAsync(
        string exe,
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        if (workingDirectory != null)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using Process? process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Не удалось запустить {exe}");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(cancellationToken);
        string output = (await stdout) + (await stderr);
        return (process.ExitCode, output);
    }
}
