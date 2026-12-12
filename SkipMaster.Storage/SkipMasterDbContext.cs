using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SkipMaster.Domain;
using SkipMaster.Storage.Entities;

namespace SkipMaster.Storage;

/// <summary>
/// База симуляции - сессии с прогрессом студента и правилами преподавателей.
/// </summary>
public sealed class SkipMasterDbContext(DbContextOptions<SkipMasterDbContext> options) : DbContext(options)
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    private static readonly ValueConverter<Dictionary<Subject, bool>, string> FlagsConverter = new(
        flags => JsonSerializer.Serialize(flags, JsonOptions),
        json => JsonSerializer.Deserialize<Dictionary<Subject, bool>>(json, JsonOptions)
            ?? new Dictionary<Subject, bool>());

    private static readonly ValueComparer<Dictionary<Subject, bool>> FlagsComparer = new(
        (left, right) => left!.Count == right!.Count && !left.Except(right!).Any(),
        flags => flags.Aggregate(0, (hash, pair) => HashCode.Combine(hash, pair.Key, pair.Value)),
        flags => new Dictionary<Subject, bool>(flags));

    public DbSet<SemesterSessionEntity> SemesterSessions => Set<SemesterSessionEntity>();

    public DbSet<TeacherRuleEntity> TeacherRules => Set<TeacherRuleEntity>();

    public DbSet<StudentRunEntity> StudentRuns => Set<StudentRunEntity>();

    public DbSet<StudentRunOutcomeEntity> StudentRunOutcomes => Set<StudentRunOutcomeEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SemesterSessionEntity>(entity =>
        {
            entity.ToTable("semester_sessions");
            entity.Property(e => e.YesterdayAsked)
                .HasColumnType("jsonb")
                .HasConversion(FlagsConverter, FlagsComparer);
            entity.Property(e => e.YesterdayAttended)
                .HasColumnType("jsonb")
                .HasConversion(FlagsConverter, FlagsComparer);
            entity.HasMany(e => e.TeacherRules)
                .WithOne(r => r.Session)
                .HasForeignKey(r => r.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeacherRuleEntity>(entity =>
        {
            entity.ToTable("teacher_rules");
            entity.HasIndex(e => new { e.SessionId, e.Subject }).IsUnique();
        });

        modelBuilder.Entity<StudentRunEntity>(entity =>
        {
            entity.ToTable("student_runs");
            entity.HasKey(e => e.Id);
            // каскад при удалении прогона - дефолт EF для обязательной связи, явно не задаём
            entity.HasMany(e => e.Outcomes)
                .WithOne(o => o.Run)
                .HasForeignKey(o => o.RunId);
        });

        modelBuilder.Entity<StudentRunOutcomeEntity>(entity =>
        {
            entity.ToTable("student_run_outcomes");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.RunId, e.Day, e.Subject }).IsUnique();
        });
    }
}
