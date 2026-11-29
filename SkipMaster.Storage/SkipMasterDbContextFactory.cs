using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SkipMaster.Storage;

/// <summary>
/// Точка входа для dotnet ef - строка подключения берется из переменной среды SKIPMASTER_CONNECTION_STRING.
/// </summary>
public sealed class SkipMasterDbContextFactory : IDesignTimeDbContextFactory<SkipMasterDbContext>
{
    private const string LocalConnectionString =
        "Host=localhost;Port=5433;Database=skipmaster;Username=skipmaster;Password=skipmaster";

    public SkipMasterDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SkipMasterDbContext>();
        string? connectionString = Environment.GetEnvironmentVariable("SKIPMASTER_CONNECTION_STRING");
        optionsBuilder.UseNpgsql(connectionString ?? LocalConnectionString);
        return new SkipMasterDbContext(optionsBuilder.Options);
    }
}
