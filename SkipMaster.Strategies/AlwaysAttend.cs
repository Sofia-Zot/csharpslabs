using System;
using System.Linq;
using SkipMaster.Domain;

namespace SkipMaster.Strategies;

/// <summary>
/// Базовая стратегия - студент посещает все пары; рабочая стратегия прогулов будет разработана в финале курса.
/// </summary>
public sealed class AlwaysAttend : ISkipStrategy
{
    public string Name => "Посещать все пары";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        // true = посетить пару; посещаем все шесть
        return Enumerable.Repeat(true, Enum.GetValues<Subject>().Length).ToArray();
    }
}
