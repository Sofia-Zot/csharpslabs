using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.Domain;

namespace SkipMaster.StudentClient.History;

/// <summary>
/// Http-клиент к Сервису Истории - запись исхода дня, 3 попытки с паузой 1 с.
/// </summary>
public sealed class HistoryHttpClient(IHttpClientFactory httpFactory, ILogger<HistoryHttpClient> logger)
    : IHistoryClient
{
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public async Task RecordAsync(RunOutcome outcome, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                HttpClient client = httpFactory.CreateClient("history");
                HttpResponseMessage response = await client.PostAsJsonAsync(
                    "/history",
                    new { day = outcome.Day, subject = outcome.Subject.ToString(), asked = outcome.Asked },
                    cancellationToken);
                response.EnsureSuccessStatusCode();
                return;
            }
            catch (HttpRequestException) when (attempt < MaxAttempts)
            {
                logger.LogWarning(
                    "Сервис Истории не ответил (попытка {Attempt} из {MaxAttempts}) - повторяю",
                    attempt, MaxAttempts);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    public async Task<bool> IsDayReadyAsync(int day, CancellationToken cancellationToken)
    {
        HttpClient client = httpFactory.CreateClient("history");
        bool? ready = await client.GetFromJsonAsync<bool?>(
            $"/ready?day={day}", cancellationToken);
        return ready == true;
    }
}
