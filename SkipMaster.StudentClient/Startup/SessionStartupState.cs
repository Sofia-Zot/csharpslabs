namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Выбор режима из стартового меню, сделанный до старта хоста.
/// </summary>
public sealed class SessionStartupState
{
    public bool ContinueSession { get; set; }
}
