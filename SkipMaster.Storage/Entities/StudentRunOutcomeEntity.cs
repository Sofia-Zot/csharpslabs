using SkipMaster.Domain;

namespace SkipMaster.Storage.Entities;

/// <summary>
/// Исход опроса по предмету за день внутри прогона - «вчера» для сидирования Сервиса Истории.
/// </summary>
public sealed class StudentRunOutcomeEntity
{
    public int Id { get; set; }

    public int RunId { get; set; }

    public int Day { get; set; }

    public Subject Subject { get; set; }

    public bool Asked { get; set; }

    public StudentRunEntity Run { get; set; } = null!;
}
