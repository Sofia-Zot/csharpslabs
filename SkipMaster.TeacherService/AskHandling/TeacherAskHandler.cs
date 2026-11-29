using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Domain;
using SkipMaster.TeacherService.Contracts;
using SkipMaster.TeacherService.HistorySync;

namespace SkipMaster.TeacherService.AskHandling;

/// <summary>
/// Отвечает студенту по скрытому правилу и пишет исход опроса в Сервис Истории.
/// </summary>
public sealed class TeacherAskHandler(
    Teacher teacher,
    IAskRule rule,
    IHistoryReader historyReader,
    IHistoryWriter historyWriter,
    IRandomSource random)
{
    public async Task<AskResponse> HandleAsync(int day, CancellationToken cancellationToken)
    {
        YesterdayInfo yesterday = await GetYesterdayAsync(day, cancellationToken);

        // спрашиваем независимо от присутствия, иначе прогул и спросили не случится никогда
        bool asked = teacher.Ask(yesterday, random);
        await historyWriter.RecordOutcomeAsync(day, teacher.Subject, asked, cancellationToken);

        return new AskResponse(day, teacher.Subject.ToString(), asked);
    }

    private async Task<YesterdayInfo> GetYesterdayAsync(int day, CancellationToken cancellationToken)
    {
        if (day == 1 || rule.WatchedSubjects.Count == 0)
        {
            return YesterdayInfo.AllNotAsked();
        }

        var asked = new Dictionary<Subject, bool>();
        foreach (Subject watched in rule.WatchedSubjects)
        {
            bool? outcome = await historyReader.GetAskedAsync(day - 1, watched, cancellationToken);
            asked[watched] = outcome == true;
        }

        return YesterdayInfo.FromAsked(asked);
    }
}
