using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.StudentClient.History;

namespace SkipMaster.StudentClient.Readiness;

/// <summary>
/// Барьер дня - ждет, пока Сервис Истории не подтвердит готовность дня: все исходы дня уже записаны.
/// </summary>
public sealed class DayReadinessWaiter(
    IHistoryClient history,
    ILogger<DayReadinessWaiter> logger,
    TimeSpan? timeout = null,
    TimeSpan? pollInterval = null)
{
    // значения по умолчанию - боевые; в тестах передаем короткие
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(60);

    private readonly TimeSpan _pollInterval = pollInterval ?? TimeSpan.FromSeconds(1);

    // false - время вышло, вызывающий обязан штатно завершиться
    public async Task<bool> WaitDayReadyAsync(int day, CancellationToken cancellationToken)
    {
        DateTime deadline = DateTime.UtcNow + _timeout;
        bool waitingLogged = false;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (await history.IsDayReadyAsync(day, cancellationToken))
                {
                    return true;
                }
            }
            catch (HttpRequestException)
            {
                // история перезапускалась - просто опрашиваем дальше
            }

            if (!waitingLogged)
            {
                logger.LogInformation("Жду готовности дня {Day} в Сервисе Истории...", day);
                waitingLogged = true;
            }

            await Task.Delay(_pollInterval, cancellationToken);
        }

        logger.LogError(
            "День {Day} не стал готовым за {Timeout:F0} с. " +
            "Если Сервис Истории был перезапущен посреди прогона, запустите клиент заново " +
            "и выберите продолжение незавершенного семестра - сидирование восстановит «вчера». " +
            "Завершаю работу штатно.",
            day,
            _timeout.TotalSeconds);
        return false;
    }
}
