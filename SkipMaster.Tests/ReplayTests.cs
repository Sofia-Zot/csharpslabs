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
