using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkipMaster.Domain;

namespace SkipMaster.StudentClient.Teachers;

/// <summary>
/// Http-клиент к преподавателям - именованные клиенты по предметам, повторы при сбоях сети.
/// </summary>
public sealed class TeacherHttpClient(IHttpClientFactory httpFactory, ILogger<TeacherHttpClient> logger)
    : ITeacherClient
{
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public async Task<bool> AskAsync(Subject subject, int day, bool attended, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                HttpClient client = httpFactory.CreateClient($"teacher-{subject}");
                HttpResponseMessage response = await client.PostAsJsonAsync(
                    "/ask", new AskRequest(day, attended), cancellationToken);
                response.EnsureSuccessStatusCode();

                AskResponse? payload = await response.Content.ReadFromJsonAsync<AskResponse>(cancellationToken);
                return payload?.Asked
                    ?? throw new InvalidOperationException("Преподаватель вернул пустой ответ");
            }
            catch (HttpRequestException) when (attempt < MaxAttempts)
            {
                logger.LogWarning(
                    "Преподаватель по {Subject} не ответил (попытка {Attempt} из {MaxAttempts}) - повторяю",
                    subject, attempt, MaxAttempts);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    public async Task<bool> CheckHealthAsync(Subject subject, CancellationToken cancellationToken)
    {
        try
        {
            HttpClient client = httpFactory.CreateClient($"teacher-{subject}");
            HttpResponseMessage response = await client.GetAsync("/health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            // таймаут http-клиента - сервис не готов
            return false;
        }
    }
}
