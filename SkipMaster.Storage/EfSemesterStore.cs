using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Domain;
using SkipMaster.Storage.Entities;

namespace SkipMaster.Storage;

/// <summary>
/// Хранилище сессий на EF Core - при первом сохранении создает сессию с правилами, дальше обновляет ее.
/// </summary>
public sealed class EfSemesterStore(SkipMasterDbContext context) : ISemesterStore
{
    private int? _activeSessionId;

    public async Task SaveAsync(SessionSnapshot snapshot)
    {
        SemesterSessionEntity? session = null;
        if (_activeSessionId.HasValue)
        {
            session = await context.SemesterSessions
                .FirstOrDefaultAsync(s => s.Id == _activeSessionId.Value);
        }

        if (session == null)
        {
            session = NewSession(snapshot);
            context.SemesterSessions.Add(session);
        }

        session.CurrentDay = snapshot.CurrentDay;
        session.TotalPleasure = snapshot.TotalPleasure;
        session.Exploded = snapshot.Exploded;
        session.IsFinished = snapshot.Exploded;
        session.YesterdayAsked = new Dictionary<Subject, bool>(snapshot.YesterdayAsked);

        await context.SaveChangesAsync();
        _activeSessionId = session.Id;
    }

    public async Task<SessionSnapshot?> LoadUnfinishedAsync()
    {
        SemesterSessionEntity? session = await context.SemesterSessions
            .Include(s => s.TeacherRules)
            .Where(s => !s.IsFinished)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync();

        if (session == null)
        {
            return null;
        }

        _activeSessionId = session.Id;
        return ToSnapshot(session);
    }

    public async Task SaveProgressAsync(int currentDay, int totalPleasure, bool exploded)
    {
        SemesterSessionEntity? session = null;
        if (_activeSessionId.HasValue)
        {
            session = await context.SemesterSessions
                .FirstOrDefaultAsync(s => s.Id == _activeSessionId.Value);
        }

        if (session == null)
        {
            session = new SemesterSessionEntity();
            context.SemesterSessions.Add(session);
        }

        session.CurrentDay = currentDay;
        session.TotalPleasure = totalPleasure;
        session.Exploded = exploded;
        session.IsFinished = exploded;

        await context.SaveChangesAsync();
        _activeSessionId = session.Id;
    }

    public async Task<SessionProgress?> LoadUnfinishedProgressAsync()
    {
        SemesterSessionEntity? session = await context.SemesterSessions
            .Where(s => !s.IsFinished)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync();

        if (session == null)
        {
            return null;
        }

        _activeSessionId = session.Id;
        return new SessionProgress(session.CurrentDay, session.TotalPleasure);
    }

    private static SemesterSessionEntity NewSession(SessionSnapshot snapshot)
    {
        var session = new SemesterSessionEntity();
        foreach (AskRuleDescription rule in snapshot.Rules)
        {
            session.TeacherRules.Add(new TeacherRuleEntity
            {
                Subject = rule.Subject,
                RuleType = (int)rule.Kind,
                SubjectA = rule.SubjectA,
                SubjectB = rule.SubjectB,
            });
        }

        return session;
    }

    private static SessionSnapshot ToSnapshot(SemesterSessionEntity session)
    {
        return new SessionSnapshot
        {
            CurrentDay = session.CurrentDay,
            TotalPleasure = session.TotalPleasure,
            Exploded = session.Exploded,
            YesterdayAsked = new Dictionary<Subject, bool>(session.YesterdayAsked),
            Rules = session.TeacherRules
                .OrderBy(rule => (int)rule.Subject)
                .Select(rule => new AskRuleDescription(
                    rule.Subject,
                    (AskRuleKind)rule.RuleType,
                    rule.SubjectA,
                    rule.SubjectB))
                .ToArray(),
        };
    }
}
