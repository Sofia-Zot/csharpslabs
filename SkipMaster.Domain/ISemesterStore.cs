using System.Threading.Tasks;

namespace SkipMaster.Domain;

/// <summary>
/// Хранилище сессий - сохраняет прогресс по дням и отдает незавершенную сессию для продолжения.
/// </summary>
public interface ISemesterStore
{
    Task SaveAsync(SessionSnapshot snapshot);

    Task<SessionSnapshot?> LoadUnfinishedAsync();

    Task SaveProgressAsync(int currentDay, int totalPleasure, bool exploded);

    Task<SessionProgress?> LoadUnfinishedProgressAsync();
}
