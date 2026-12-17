namespace SkipMaster.Benchmark;

/// <summary>
/// Отчет серии: манифест, per-semester результаты и метрики каждого кандидата.
/// </summary>
public sealed class BatchReport
{
    private readonly Dictionary<string, List<PerSemesterResult>> _results = new();

    private readonly Dictionary<string, TimeSpan> _elapsed = new();

    internal BatchReport(SemesterManifest manifest)
    {
        Manifest = manifest;
    }

    public SemesterManifest Manifest { get; }

    public IReadOnlyList<string> CandidateNames => _results.Keys.ToArray();

    public IReadOnlyList<PerSemesterResult> ResultsOf(string candidateName) => _results[candidateName];

    public TimeSpan ElapsedOf(string candidateName) => _elapsed[candidateName];

    public CandidateMetrics MetricsOf(string candidateName)
        => CandidateMetrics.Compute(_results[candidateName]);

    internal void Add(string candidateName, List<PerSemesterResult> results, TimeSpan elapsed)
    {
        _results.Add(candidateName, results);
        _elapsed.Add(candidateName, elapsed);
    }
}
