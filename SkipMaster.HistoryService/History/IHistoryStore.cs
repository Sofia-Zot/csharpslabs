using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.HistoryService.History;

/// <summary>
/// Хранилище исходов опросов - кто и когда спросил; метки готовности дня для барьера.
/// </summary>
public interface IHistoryStore
{
    Task RecordAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken);

    // null - записи за этот день по предмету нет
    Task<bool?> TryGetAsync(int day, Subject subject, CancellationToken cancellationToken);

    // день закрыт маркером или засидирован напрямую - данные за него полны
    Task MarkDayReadyAsync(int day, CancellationToken cancellationToken);

    Task<bool> IsDayReadyAsync(int day, CancellationToken cancellationToken);
}
