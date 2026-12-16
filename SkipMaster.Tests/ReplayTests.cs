using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using SkipMaster.Benchmark;
using SkipMaster.Benchmark.Replay;
using SkipMaster.Strategies;
using Xunit;

namespace SkipMaster.Tests;

public class ReplayTests
{
    [Fact]
    public void RunReplay_DeterministicRulesWithoutDraws_IdenticalSemesters()
    {
        // оба семестра: все шесть преподавателей спрашивают, только если вчера спросили Calculus;
        // вчера дня 1 пусто - опросов нет вообще, draws не нужны
        string json = BuildManifest(
            seed: 1,
            rules: "[[1,0,-1],[1,0,-1],[1,0,-1],[1,0,-1],[1,0,-1],[1,0,-1]]",
            drawsBase64: "",
            count: 2);

        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json, Encoding.UTF8);
        try
        {
            LatentManifest manifest = LatentManifestLoader.Load(path);
            var runner = new BatchRunner();
            BatchReport report = runner.RunReplay(
                manifest, new[] { new BatchCandidate("always-attend", () => new AlwaysAttend()) });

            IReadOnlyList<PerSemesterResult> results = report.ResultsOf("always-attend");
            Assert.Equal(2, results.Count);
            foreach (PerSemesterResult result in results)
            {
                Assert.False(result.Exploded);
                Assert.Equal(100, result.Score);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReplayRandomSource_Exhausted_Throws()
    {
        var source = new ReplayRandomSource(new[] { true });
        Assert.Equal(0.25, source.NextDouble());
        Assert.Throws<InvalidOperationException>(() => source.NextDouble());
    }

    [Fact]
    public void LatentManifestLoader_BitsUnpackLsbFirst()
    {
        // два семестра по одному байту 0b1010_0001: биты 0,5,7 = true
        string draws = Convert.ToBase64String(new byte[] { 0b1010_0001 });
        string json = BuildManifest(seed: 7, count: 2, rules: RandomRules(), drawsBase64: draws);
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json, Encoding.UTF8);
        try
        {
            LatentManifest manifest = LatentManifestLoader.Load(path);
            Assert.Equal(new[] { true, false, false, false, false, true, false, true }, manifest.Semesters[0].Draws);
            Assert.Equal(2, manifest.Semesters.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Export_ThenReplayMatchesGeneratedWorld()
    {
        // экспортированный манифест реплеится в точности как сгенерированный мир из тех же seed'ов
        const long masterSeed = 284432;
        const int count = 5;
        var generated = new SemesterManifest(masterSeed, count);
        var candidates = new[] { new BatchCandidate("f2a", () => new BayesTerminalStrategy()) };

        BatchReport direct = new BatchRunner().Run(generated, candidates);

        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            ManifestExporter.Export(masterSeed, count, path);
            LatentManifest exported = LatentManifestLoader.Load(path);
            BatchReport replay = new BatchRunner().RunReplay(exported, candidates);

            // seed в replay-отчёте - мастер-сид, а не семестровый, поэтому сравниваем исходы
            IReadOnlyList<PerSemesterResult> directResults = direct.ResultsOf("f2a");
            IReadOnlyList<PerSemesterResult> replayResults = replay.ResultsOf("f2a");
            Assert.Equal(directResults.Count, replayResults.Count);
            for (int i = 0; i < directResults.Count; i++)
            {
                Assert.Equal(directResults[i].Score, replayResults[i].Score);
                Assert.Equal(directResults[i].Exploded, replayResults[i].Exploded);
                Assert.Equal(directResults[i].ExpelDay, replayResults[i].ExpelDay);
                Assert.Equal(directResults[i].DaysCompleted, replayResults[i].DaysCompleted);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string RandomRules()
    {
        return "[[0,-1,-1],[0,-1,-1],[0,-1,-1],[0,-1,-1],[0,-1,-1],[0,-1,-1]]";
    }

    private static string BuildManifest(long seed, int count, string rules, string drawsBase64)
    {
        var builder = new StringBuilder();
        builder.Append($"{{\"version\":\"replay-manifest-v1\",\"seed\":{seed},\"n\":{count},");
        builder.Append("\"days\":100,\"subjects\":6,\"semesters\":[");
        for (int i = 0; i < count; i++)
        {
            builder.Append($"{{\"rules\":{rules},\"draws\":\"{drawsBase64}\"}}");
            if (i + 1 < count)
            {
                builder.Append(',');
            }
        }

        builder.Append("]}");
        return builder.ToString();
    }
}
