using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.StudentClient.History;

/// <summary>
/// Сетевой доступ к Сервису Истории - сидирование «вчера» при продолжении прогона (upsert, повторы при сбоях),
/// опрос готовности дня для барьера дня.
/// </summary>
public interface IHistoryClient
{
    Task RecordAsync(RunOutcome outcome, CancellationToken cancellationToken);

    Task<bool> IsDayReadyAsync(int day, CancellationToken cancellationToken);
}
