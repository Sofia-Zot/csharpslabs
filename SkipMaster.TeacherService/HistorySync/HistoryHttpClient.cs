using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.TeacherService.HistorySync;

/// <summary>
/// Http-адаптер к Сервису Истории - читает и пишет исходы, повторяет сетевые сбои.
/// </summary>
public sealed class HistoryHttpClient(HttpClient http) : IHistoryReader, IHistoryWriter
{
    private const int MaxAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public Task<bool?> GetAskedAsync(int day, Subject subject, CancellationToken cancellationToken)
    {
        return WithRetriesAsync(async () =>
        {
            var response = await http.GetFromJsonAsync<HistoryAskOutcomeResponse>(
                $"/history?day={day}&subject={subject}", cancellationToken);
            return response?.Asked;
        }, cancellationToken);
    }

    public async Task RecordOutcomeAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken)
    {
        await WithRetriesAsync(async () =>
        {
            HttpResponseMessage response = await http.PostAsJsonAsync(
                "/history", new { day, subject = subject.ToString(), asked }, cancellationToken);
            response.EnsureSuccessStatusCode();
            return true;
        }, cancellationToken);
    }

    private static async Task<T> WithRetriesAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await action();
            }
            catch (HttpRequestException) when (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }
}
