using SkipMaster.Domain;

namespace SkipMaster.Benchmark;

/// <summary>
/// Кандидат серии: имя для отчетов и фабрика свежего экземпляра стратегии.
/// Экземпляр создается заново на каждый семестр - состояние между семестрами не переносится.
/// </summary>
public sealed class BatchCandidate
{
    private readonly Func<ISkipStrategy> _factory;

    public BatchCandidate(string name, Func<ISkipStrategy> factory)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Имя кандидата не может быть пустым", nameof(name));
        }

        Name = name;
        _factory = factory;
    }

    public string Name { get; }

    public ISkipStrategy Create() => _factory();
}
