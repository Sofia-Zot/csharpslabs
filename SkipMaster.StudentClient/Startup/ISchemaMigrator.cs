using System.Threading;
using System.Threading.Tasks;

namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Накатывает миграции базы при старте клиента - на чистой базе создаются все таблицы, как в Host лабы 4.
/// </summary>
public interface ISchemaMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken);
}
