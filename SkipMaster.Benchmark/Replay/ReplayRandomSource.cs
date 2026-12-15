using SkipMaster.Domain;

namespace SkipMaster.Benchmark.Replay;

/// <summary>
/// Источник случайности для replay: отдаёт заранее сохранённые draws в порядке потребления
/// (день 1..100, предмет 0..5, только Random-правила). Обращений больше, чем сохранено, - ошибка.
/// </summary>
public sealed class ReplayRandomSource : IRandomSource
{
    private readonly bool[] _draws;

    private int _position;

    public ReplayRandomSource(bool[] draws)
    {
        _draws = draws;
    }

    public double NextDouble()
    {
        if (_position >= _draws.Length)
        {
            throw new InvalidOperationException(
                $"Replay исчерпан: обращение {_position + 1}, сохранено {_draws.Length} draws");
        }

        // true = draw был меньше 0,5 (спросили)
        return _draws[_position++] ? 0.25 : 0.75;
    }

    public int Next(int maxExclusive)
    {
        throw new NotSupportedException("Replay не генерирует правила - они заданы манифестом");
    }
}
