using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Storage;

namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Миграции EF Core - идемпотентны: на существующей базе операций нет, таблицы лабы 4 не трогаем.
/// </summary>
public sealed class EfSchemaMigrator(SkipMasterDbContext context) : ISchemaMigrator
{
    public Task MigrateAsync(CancellationToken cancellationToken)
        => context.Database.MigrateAsync(cancellationToken);
}
