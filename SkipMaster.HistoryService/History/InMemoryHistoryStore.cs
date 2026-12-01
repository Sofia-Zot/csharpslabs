using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.HistoryService.History;

/// <summary>
/// Хранилище исходов опросов в памяти процесса.
/// </summary>
public sealed class InMemoryHistoryStore : IHistoryStore
{
    private readonly ConcurrentDictionary<(int Day, Subject Subject), bool> _asked = new();

    public Task RecordAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken)
    {
        _asked[(day, subject)] = asked;
        return Task.CompletedTask;
    }

    public Task<bool?> TryGetAsync(int day, Subject subject, CancellationToken cancellationToken)
    {
        return Task.FromResult(_asked.TryGetValue((day, subject), out bool asked) ? asked : (bool?)null);
    }
}
