using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.TeacherService.HistorySync;

/// <summary>
/// Запись исходов опросов в Сервис Истории; в лабе 6 сменится на публикацию в очередь.
/// </summary>
public interface IHistoryWriter
{
    Task RecordOutcomeAsync(int day, Subject subject, bool asked, CancellationToken cancellationToken);
}
