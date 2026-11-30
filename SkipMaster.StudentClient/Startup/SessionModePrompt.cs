using System;

namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Стартовое меню - выбор режима до любого обращения к хранилищу: новый прогон или продолжение незавершённого.
/// </summary>
public static class SessionModePrompt
{
    // true - продолжить; Enter или нечисловой ввод - новый прогон
    public static bool Ask()
    {
        Console.WriteLine("1 - новый семестр");
        Console.WriteLine("2 - продолжить незавершённый");
        Console.Write("Номер режима (Enter - новый семестр): ");

        string? input = Console.ReadLine();
        return string.Equals(input?.Trim(), "2", StringComparison.Ordinal);
    }
}
