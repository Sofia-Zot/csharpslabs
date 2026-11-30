using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Teachers;

namespace SkipMaster.StudentClient.Readiness;

/// <summary>
/// Ждет готовности всех преподавателей через probe /health - студент, запущенный первым, не падает.
/// </summary>
public sealed class ServiceReadinessWaiter(
    ITeacherClient teachers,
    ILogger<ServiceReadinessWaiter> logger,
    TimeSpan? timeout = null,
    TimeSpan? pollInterval = null)
{
    // значения по умолчанию - боевые; в тестах передаем короткие
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(60);

    private readonly TimeSpan _pollInterval = pollInterval ?? TimeSpan.FromSeconds(1);

    // false - время вышло, вызывающий обязан штатно завершиться
    public async Task<bool> WaitAllTeachersAsync(CancellationToken cancellationToken)
    {
        Subject[] subjects = Enum.GetValues<Subject>();
        var logged = new HashSet<Subject>();
        DateTime deadline = DateTime.UtcNow + _timeout;

        while (DateTime.UtcNow < deadline)
        {
            bool allReady = true;

            foreach (Subject subject in subjects)
            {
                if (await teachers.CheckHealthAsync(subject, cancellationToken))
                {
                    continue;
                }

                allReady = false;
                if (logged.Add(subject))
                {
                    logger.LogInformation("Жду сервис преподавателя по {Subject}...", subject);
                }
            }

            if (allReady)
            {
                return true;
            }

            await Task.Delay(_pollInterval, cancellationToken);
        }

        logger.LogError("Сервисы преподавателей не поднялись за {Timeout} с - завершаю работу", _timeout.TotalSeconds);
        return false;
    }
}
