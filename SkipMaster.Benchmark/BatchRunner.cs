using System.Diagnostics;
using SkipMaster.Benchmark.Replay;
using SkipMaster.Domain;
using SkipMaster.Simulation;

namespace SkipMaster.Benchmark;

/// <summary>
/// Прогоняет серию семестров по манифесту для одного или нескольких кандидатов (paired-режим).
/// Каждый семестр независим: новый seed, новые правила преподавателей, свежая история
/// посещений и новый экземпляр стратегии. Семестр идет ровно 100 дней или до первого вылета.
/// </summary>
public sealed class BatchRunner
{
    public const int DaysInSemester = 100;

    // прогресс после каждого прожитого дня; подписчик сам решает, как часть печатать
    public Action<BatchDayInfo>? DayCallback { get; set; }

    public BatchReport Run(
        SemesterManifest manifest,
        IReadOnlyList<BatchCandidate> candidates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Count == 0)
        {
            throw new ArgumentException("Нужен хотя бы один кандидат", nameof(candidates));
        }

        var report = new BatchReport(manifest);
        foreach (BatchCandidate candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var results = new List<PerSemesterResult>(manifest.Count);
            for (int i = 0; i < manifest.Count; i++)
            {
                results.Add(RunGeneratedSemester(manifest, i, candidate));
            }

            watch.Stop();
            report.Add(candidate.Name, results, watch.Elapsed);
        }

        return report;
    }

    // replay: мир собирается из заранее сохранённого манифеста - те же скрытые исходы, что у эталона
    public BatchReport RunReplay(
        LatentManifest manifest,
        IReadOnlyList<BatchCandidate> candidates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Count == 0)
        {
            throw new ArgumentException("Нужен хотя бы один кандидат", nameof(candidates));
        }

        var report = new BatchReport(new SemesterManifest(manifest.Seed, manifest.Semesters.Count));
        foreach (BatchCandidate candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var results = new List<PerSemesterResult>(manifest.Semesters.Count);
            for (int i = 0; i < manifest.Semesters.Count; i++)
            {
                LatentSemester semester = manifest.Semesters[i];
                var days = new DayGenerator(new ReplayRandomSource(semester.Draws));
                var runner = new SemesterRunner(
                    days,
                    semester.CreateTeachers(),
                    candidate.Create(),
                    new InMemoryStudentHistory());
                results.Add(RunSemesterLoop(runner, i, manifest.Seed));
            }

            watch.Stop();
            report.Add(candidate.Name, results, watch.Elapsed);
        }

        return report;
    }

    private PerSemesterResult RunGeneratedSemester(
        SemesterManifest manifest, int semesterIndex, BatchCandidate candidate)
    {
        // мир собирается заново из seed'а семестра - тот же seed дает тот же скрытый поток опросов
        var random = new DefaultRandomSource(unchecked((int)manifest.SemesterSeed(semesterIndex)));
        var rules = new RuleGenerator(random);
        var teachers = new TeacherProvider(rules);
        var days = new DayGenerator(random);
        var history = new InMemoryStudentHistory();
        var runner = new SemesterRunner(days, teachers, candidate.Create(), history);
        return RunSemesterLoop(runner, semesterIndex, manifest.SemesterSeed(semesterIndex));
    }

    private PerSemesterResult RunSemesterLoop(SemesterRunner runner, int semesterIndex, long seed)
    {
        int expelDay = 0;
        while (!runner.Exploded && runner.CurrentDay <= DaysInSemester)
        {
            runner.MakeStep();
            if (runner.Exploded)
            {
                expelDay = runner.CurrentDay - 1;
            }

            DayCallback?.Invoke(new BatchDayInfo(
                semesterIndex,
                runner.CurrentDay - 1,
                runner.TotalPleasure,
                runner.Exploded));
        }

        return new PerSemesterResult(
            semesterIndex,
            seed,
            runner.TotalPleasure,
            runner.Exploded,
            expelDay,
            runner.CurrentDay - 1);
    }
}
