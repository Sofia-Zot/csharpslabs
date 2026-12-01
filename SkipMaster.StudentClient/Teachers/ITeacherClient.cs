using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;

namespace SkipMaster.StudentClient.Teachers;

/// <summary>
/// Сетевой доступ к преподавателям - один интерфейс на все предметы, адреса из конфигурации.
/// </summary>
public interface ITeacherClient
{
    Task<bool> AskAsync(Subject subject, int day, bool attended, CancellationToken cancellationToken);

    Task<bool> CheckHealthAsync(Subject subject, CancellationToken cancellationToken);
}
