using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.HistoryService.History;

/// <summary>
/// Хранилище исходов опросов - кто и когда спрашивал.
/// </summary>
public interface IHistoryStore
{
    Task RecordAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken);

    // null - записи за этот день по предмету нет
    Task<bool?> TryGetAsync(int day, Subject subject, CancellationToken cancellationToken);
}
