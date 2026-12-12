using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using SkipMaster.StudentClient.Orchestration;
using Xunit;

namespace SkipMaster.Tests;

public class InfrastructureStarterTests
{
    [Fact]
    public async Task EnsureAsync_PortsAlreadyOpen_NoDockerCommands()
    {
        var commands = new List<(string Exe, string Args)>();
        var starter = CreateStarter(commands, openPorts: new HashSet<int> { 5433, 5672 });

        await starter.EnsureAsync(CancellationToken.None);

        Assert.Empty(commands);
    }

    [Fact]
    public async Task EnsureAsync_PostgresDownContainerExists_StartsContainerAndWaitsPort()
    {
        var commands = new List<(string Exe, string Args)>();
        var openPorts = new HashSet<int> { 5672 };
        var starter = CreateStarter(commands, openPorts, portsOpenAfterChecks: 2);

        await starter.EnsureAsync(CancellationToken.None);

        // docker info -> ps -a (контейнер найден) -> start -> готовность
        Assert.Equal(new[] { "info", "ps", "start" }, CommandKinds(commands));
        Assert.Contains(commands, c => c.Args.Contains("start skipmaster-postgres", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnsureAsync_RabbitDownNoContainer_RunsNewContainer()
    {
        var commands = new List<(string Exe, string Args)>();
        var openPorts = new HashSet<int> { 5433 };
        var starter = CreateStarter(commands, openPorts, rabbitExists: false, portsOpenAfterChecks: 2);

        await starter.EnsureAsync(CancellationToken.None);

        Assert.Contains(commands, c => c.Args.Contains("run -d --name skipmaster-rabbitmq", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnsureAsync_DockerUnavailable_ThrowsClearError()
    {
        var commands = new List<(string Exe, string Args)>();
        var starter = CreateStarter(commands, openPorts: new HashSet<int>(), dockerWorks: false, dockerDesktopPaths: Array.Empty<string>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => starter.EnsureAsync(CancellationToken.None));

        Assert.Contains("Docker недоступен", exception.Message);
    }

    [Fact]
    public async Task EnsureAsync_PortNeverOpens_ThrowsWithHint()
    {
        var commands = new List<(string Exe, string Args)>();
        var starter = CreateStarter(
            commands,
            openPorts: new HashSet<int> { 5672 },
            portsOpenAfterChecks: int.MaxValue,
            portWaitTimeout: TimeSpan.FromMilliseconds(10));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => starter.EnsureAsync(CancellationToken.None));

        Assert.Contains("PostgreSQL", exception.Message);
    }

    private static InfrastructureStarter CreateStarter(
        List<(string Exe, string Args)> commands,
        HashSet<int> openPorts,
        bool dockerWorks = true,
        bool rabbitExists = true,
        int portsOpenAfterChecks = 0,
        TimeSpan? portWaitTimeout = null,
        string[]? dockerDesktopPaths = null)
    {
        // после стольких проверок порта он «открывается» (контейнер поднялся)
        int portChecksLeft = portsOpenAfterChecks;

        Task<bool> PortOpen(int port, CancellationToken _)
        {
            if (openPorts.Contains(port))
            {
                return Task.FromResult(true);
            }

            if (portChecksLeft > 0 && --portChecksLeft == 0)
            {
                openPorts.Add(port);
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }

        async Task<(int Code, string Output)> Runner(
            string exe, IReadOnlyList<string> args, string? workingDirectory, CancellationToken _)
        {
            string joined = string.Join(' ', args);
            commands.Add((exe, joined));
            await Task.Yield();

            if (joined == "info")
            {
                return dockerWorks ? (0, string.Empty) : (1, "daemon not running");
            }

            if (joined.StartsWith("ps -a", StringComparison.Ordinal))
            {
                string name = joined.Contains("postgres", StringComparison.Ordinal)
                    ? "skipmaster-postgres"
                    : "skipmaster-rabbitmq";
                bool exists = joined.Contains("postgres", StringComparison.Ordinal) || rabbitExists;
                return (0, exists ? name + "\n" : string.Empty);
            }

            return (0, string.Empty);
        }

        return new InfrastructureStarter(
            solutionRoot: ".",
            logger: NullLogger.Instance,
            portOpen: PortOpen,
            runner: Runner,
            dockerDesktopPaths: dockerDesktopPaths ?? Array.Empty<string>(),
            portWaitTimeout: portWaitTimeout);
    }

    private static List<string> CommandKinds(List<(string Exe, string Args)> commands)
    {
        return commands.Select(c => c.Args.Split(' ')[0]).ToList();
    }
}
