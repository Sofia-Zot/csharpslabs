using System;

namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Выбор режима из стартового меню.
/// </summary>
public enum SessionModeChoice
{
    NewSemester,
    ContinueSemester,
    Batch,
}

/// <summary>
/// Стартовое меню - выбор режима до любого обращения к хранилищу: новый прогон, продолжение
/// незавершенного или серия семестров (batch-прогон без сервисов и базы).
/// </summary>
public static class SessionModePrompt
{
    // Enter или нечисловой ввод - новый прогон
    public static SessionModeChoice Ask()
    {
        Console.WriteLine("1 - новый семестр");
        Console.WriteLine("2 - продолжить незавершённый");
        Console.WriteLine("3 - серия семестров (batch-прогон без сервисов)");
        Console.Write("Номер режима (Enter - новый семестр): ");

        string? input = Console.ReadLine();
        return input?.Trim() switch
        {
            "2" => SessionModeChoice.ContinueSemester,
            "3" => SessionModeChoice.Batch,
            _ => SessionModeChoice.NewSemester,
        };
    }

    // объём серии - только три фиксированных варианта; Enter или ошибка ввода - один семестр
    public static int AskBatchSize()
    {
        Console.WriteLine("1 - 1 семестр (ровно 100 дней)");
        Console.WriteLine("2 - 1000 семестров");
        Console.WriteLine("3 - 10 000 семестров");
        Console.Write("Объём серии (Enter - 1): ");

        string? input = Console.ReadLine();
        return input?.Trim() switch
        {
            "2" => 1000,
            "3" => 10000,
            _ => 1,
        };
    }
}
