using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.TeacherService.HistorySync;

/// <summary>
/// Чтение исходов прошлых дней из Сервиса Истории.
/// </summary>
public interface IHistoryReader
{
    // null - записи за этот день по предмету нет
    Task<bool?> GetAskedAsync(int day, Subject subject, CancellationToken cancellationToken);
}
