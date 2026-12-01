using System.Collections.Generic;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Domain;
using SkipMaster.Storage.Entities;

namespace SkipMaster.Storage;

/// <summary>
/// База симуляции - сессии с прогрессом студента и правилами преподавателей.
/// </summary>
public sealed class SkipMasterDbContext(DbContextOptions<SkipMasterDbContext> options) : DbContext(options)
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    public DbSet<SemesterSessionEntity> SemesterSessions => Set<SemesterSessionEntity>();

    public DbSet<TeacherRuleEntity> TeacherRules => Set<TeacherRuleEntity>();

    public DbSet<StudentRunEntity> StudentRuns => Set<StudentRunEntity>();

    public DbSet<StudentRunOutcomeEntity> StudentRunOutcomes => Set<StudentRunOutcomeEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SemesterSessionEntity>(entity =>
        {
            entity.ToTable("semester_sessions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.YesterdayAsked)
                .HasColumnType("text")
                .HasConversion(
                    flags => JsonSerializer.Serialize(flags, JsonOptions),
                    // пустая строка встречается в строках, добавленных до колонки "вчера": трактуем ее как "вчера никого не спрашивали"
                    json => string.IsNullOrEmpty(json)
                        ? new Dictionary<Subject, bool>()
                        : JsonSerializer.Deserialize<Dictionary<Subject, bool>>(json, JsonOptions)
                            ?? new Dictionary<Subject, bool>());
            entity.HasMany(e => e.TeacherRules)
                .WithOne(r => r.Session)
                .HasForeignKey(r => r.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeacherRuleEntity>(entity =>
        {
            entity.ToTable("teacher_rules");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.SessionId, e.Subject }).IsUnique();
        });

        modelBuilder.Entity<StudentRunEntity>(entity =>
        {
            entity.ToTable("student_runs");
            entity.HasKey(e => e.Id);
            entity.HasMany(e => e.Outcomes)
                .WithOne(o => o.Run)
                .HasForeignKey(o => o.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentRunOutcomeEntity>(entity =>
        {
            entity.ToTable("student_run_outcomes");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.RunId, e.Day, e.Subject }).IsUnique();
        });
    }
}
