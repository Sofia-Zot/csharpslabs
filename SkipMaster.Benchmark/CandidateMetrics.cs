namespace SkipMaster.Benchmark;

/// <summary>
/// Итоги серии по одному кандидату: среднее, медиана, вылеты, время.
/// </summary>
public sealed class CandidateMetrics
{
    private CandidateMetrics(
        int count,
        double mean,
        double meanError,
        double median,
        int expulsionCount,
        double expulsionRate,
        double survivorMean,
        int minScore,
        int maxScore)
    {
        Count = count;
        Mean = mean;
        MeanError = meanError;
        Median = median;
        ExpulsionCount = expulsionCount;
        ExpulsionRate = expulsionRate;
        SurvivorMean = survivorMean;
        MinScore = minScore;
        MaxScore = maxScore;
    }

    public int Count { get; }

    public double Mean { get; }

    public double MeanError { get; }

    public double Median { get; }

    public int ExpulsionCount { get; }

    public double ExpulsionRate { get; }

    public double SurvivorMean { get; }

    public int MinScore { get; }

    public int MaxScore { get; }

    public static CandidateMetrics Compute(IReadOnlyList<PerSemesterResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        if (results.Count == 0)
        {
            throw new ArgumentException("Серия пуста", nameof(results));
        }

        int count = results.Count;
        var scores = results.Select(r => r.Score).ToArray();
        int expulsionCount = results.Count(r => r.Exploded);
        var survivors = results.Where(r => !r.Exploded).ToArray();

        double mean = scores.Average();
        double variance = scores.Length > 1
            ? scores.Sum(s => (s - mean) * (s - mean)) / (scores.Length - 1)
            : 0.0;

        return new CandidateMetrics(
            count,
            mean,
            Math.Sqrt(variance / count),
            MedianOf(scores),
            expulsionCount,
            expulsionCount / (double)count,
            survivors.Length > 0 ? survivors.Average(r => r.Score) : 0.0,
            scores.Min(),
            scores.Max());
    }

    public string ToDisplayString(string candidateName, TimeSpan elapsed)
    {
        return string.Join(Environment.NewLine,
            $"Кандидат: {candidateName}",
            $"  семестров: {Count}, время серии: {elapsed.TotalSeconds:F1} с",
            $"  среднее: {Mean:F3} (SE {MeanError:F3}), медиана: {Median:F1}",
            $"  вылеты: {ExpulsionCount} ({ExpulsionRate:P2}), среднее выживших: {SurvivorMean:F3}",
            $"  балл: от {MinScore} до {MaxScore}");
    }

    private static double MedianOf(int[] sortedSource)
    {
        int[] ordered = sortedSource.OrderBy(v => v).ToArray();
        int mid = ordered.Length / 2;
        return ordered.Length % 2 == 1
            ? ordered[mid]
            : (ordered[mid - 1] + ordered[mid]) / 2.0;
    }
}
