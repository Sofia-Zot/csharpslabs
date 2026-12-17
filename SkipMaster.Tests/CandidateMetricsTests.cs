using SkipMaster.Benchmark;
using Xunit;

namespace SkipMaster.Tests;

public class CandidateMetricsTests
{
    [Fact]
    public void Compute_KnownSample()
    {
        var results = new[]
        {
            new PerSemesterResult(0, 1, 130, false, 0, 100),
            new PerSemesterResult(1, 2, 0, true, 40, 40),
            new PerSemesterResult(2, 3, 110, false, 0, 100),
            new PerSemesterResult(3, 4, 120, false, 0, 100),
        };

        CandidateMetrics metrics = CandidateMetrics.Compute(results);

        Assert.Equal(4, metrics.Count);
        Assert.Equal(90.0, metrics.Mean);
        Assert.Equal(115.0, metrics.Median);
        Assert.Equal(1, metrics.ExpulsionCount);
        Assert.Equal(0.25, metrics.ExpulsionRate);
        Assert.Equal(120.0, metrics.SurvivorMean);
        Assert.Equal(0, metrics.MinScore);
        Assert.Equal(130, metrics.MaxScore);
    }

    [Fact]
    public void Compute_AllExpelled_SurvivorMeanIsZero()
    {
        var results = new[]
        {
            new PerSemesterResult(0, 1, 0, true, 10, 10),
            new PerSemesterResult(1, 2, 0, true, 20, 20),
        };

        CandidateMetrics metrics = CandidateMetrics.Compute(results);

        Assert.Equal(1.0, metrics.ExpulsionRate);
        Assert.Equal(0.0, metrics.SurvivorMean);
    }
}
