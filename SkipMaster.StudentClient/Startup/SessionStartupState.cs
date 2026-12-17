namespace SkipMaster.StudentClient.Startup;

/// <summary>
/// Выбор режима из стартового меню, сделанный до старта хоста.
/// BatchSemesters задан - режим серии семестров (без сервисов, базы и оркестрации).
/// </summary>
public sealed class SessionStartupState
{
    public bool ContinueSession { get; set; }

    public int? BatchSemesters { get; set; }

    // master seed серии; null - встроенный seed по умолчанию
    public long? BatchMasterSeed { get; set; }
}
