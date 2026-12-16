using System.Collections.Generic;
using System.Linq;
using SkipMaster.Benchmark;
using Xunit;

namespace SkipMaster.Tests;

public class BatchRunnerTests
{
    [Fact]
    public void Run_AlwaysAttendSurvivesAllSemestersWithFullScore()
    {
        var manifest = new SemesterManifest(610001, 3);
        var runner = new BatchRunner();

        BatchReport report = runner.Run(manifest, new[] { AlwaysAttendCandidate() });

        IReadOnlyList<PerSemesterResult> results = report.ResultsOf("always-attend");
        Assert.Equal(3, results.Count);
        foreach (PerSemesterResult result in results)
        {
            Assert.False(result.Exploded);
            Assert.Equal(BatchRunner.DaysInSemester, result.DaysCompleted);
            Assert.Equal(BatchRunner.DaysInSemester, result.Score);
            Assert.Equal(0, result.Skips);
        }
    }

    [Fact]
    public void Run_SameManifestTwice_IdenticalResults()
    {
        var manifest = new SemesterManifest(610001, 5);
        var runner = new BatchRunner();

        BatchReport first = runner.Run(manifest, ComparisonCandidates());
        BatchReport second = runner.Run(manifest, ComparisonCandidates());

        foreach (string candidate in first.CandidateNames)
        {
            Assert.Equal(first.ResultsOf(candidate), second.ResultsOf(candidate));
        }
    }

    [Fact]
    public void Run_PairedCandidatesShareSeeds()
    {
        var manifest = new SemesterManifest(610001, 4);

        BatchReport report = new BatchRunner().Run(manifest, ComparisonCandidates());

        IReadOnlyList<PerSemesterResult> attend = report.ResultsOf("always-attend");
        IReadOnlyList<PerSemesterResult> lastOutcome = report.ResultsOf("last-outcome");
        Assert.Equal(attend.Select(r => r.Seed), lastOutcome.Select(r => r.Seed));
    }

    [Fact]
    public void Run_DayCallbackReportsEveryDay()
    {
        var manifest = new SemesterManifest(610001, 1);
        var runner = new BatchRunner();
        var days = new List<int>();
        runner.DayCallback = info => days.Add(info.Day);

        runner.Run(manifest, new[] { AlwaysAttendCandidate() });

        Assert.Equal(BatchRunner.DaysInSemester, days.Count);
        Assert.Equal(Enumerable.Range(1, BatchRunner.DaysInSemester), days);
    }

    // набор для paired-тестов: меню серии отдаёт только F2a, а тесты сравнения
    // кандидатов на одном манифесте берут явный список
    private static IReadOnlyList<BatchCandidate> ComparisonCandidates()
    {
        return new[]
        {
            AlwaysAttendCandidate(),
            new BatchCandidate("last-outcome", () => new SkipMaster.Strategies.LastOutcomeStrategy()),
        };
    }

    private static BatchCandidate AlwaysAttendCandidate()
    {
        return new BatchCandidate("always-attend", () => new SkipMaster.Strategies.AlwaysAttend());
    }
}
