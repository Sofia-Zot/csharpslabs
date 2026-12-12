namespace SkipMaster.Messaging;

/// <summary>
/// Подключение к RabbitMQ - секция конфигурации RabbitMq.
/// </summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Uri { get; set; } = "amqp://guest:guest@localhost:5672";

    public string Queue { get; set; } = "skipmaster-ask-outcomes";
}
