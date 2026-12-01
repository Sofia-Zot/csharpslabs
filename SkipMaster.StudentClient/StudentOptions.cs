namespace SkipMaster.StudentClient;

/// <summary>
/// Настройки клиента студента - пауза между днями, адрес Истории и режим оркестрации.
/// </summary>
public sealed class StudentOptions
{
    public int DayDelayMilliseconds { get; set; } = 200;

    public string HistoryServiceUrl { get; set; } = "http://localhost:5100";

    public OrchestrationOptions Orchestration { get; set; } = new();
}

/// <summary>
/// Оркестрация - клиент сам поднимает дочерние процессы сервисов; выключается для compose и тестов.
/// </summary>
public sealed class OrchestrationOptions
{
    public bool Enabled { get; set; } = true;
}
