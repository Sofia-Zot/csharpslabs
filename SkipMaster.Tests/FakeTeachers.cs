using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Teachers;

namespace SkipMaster.Tests;

/// <summary>
/// Фейк сетевого клиента к преподавателям - задает ответ на опрос, считает обращения.
/// </summary>
internal sealed class FakeTeachers : ITeacherClient
{
    public bool Asked { get; set; }

    public bool Healthy { get; set; } = true;

    public int AskCount { get; private set; }

    public Task<bool> AskAsync(Subject subject, int day, bool attended, CancellationToken cancellationToken)
    {
        AskCount++;
        return Task.FromResult(Asked);
    }

    public Task<bool> CheckHealthAsync(Subject subject, CancellationToken cancellationToken)
    {
        return Task.FromResult(Healthy);
    }
}
