using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkipMaster.Domain;
using SkipMaster.Storage;

namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Стартовое меню - новый семестр или продолжение незавершённого.
/// </summary>
public static class SessionModePrompt
{
    // true - продолжить; Enter или нечисловой ввод - новый семестр
    public static async Task<bool> AskAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<SkipMasterDbContext>();
        await context.Database.MigrateAsync();

        var store = services.GetRequiredService<ISemesterStore>();
        SessionProgress? progress = await store.LoadUnfinishedProgressAsync();

        Console.WriteLine("1 - новый семестр");
        Console.WriteLine(progress == null
            ? "2 - продолжить незавершённый"
            : $"2 - продолжить незавершённый (день {progress.CurrentDay}, удовольствие {progress.TotalPleasure})");
        Console.Write("Номер режима (Enter - новый семестр): ");

        string? input = Console.ReadLine();
        bool continueMode = string.Equals(input?.Trim(), "2", StringComparison.Ordinal);

        if (continueMode && progress == null)
        {
            Console.WriteLine("Незавершённой сессии в базе нет - начинаем новый семестр");
            return false;
        }

        return continueMode;
    }
}
