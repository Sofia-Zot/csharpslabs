using System.Text.Json;

namespace SkipMaster.Benchmark.Replay;

/// <summary>
/// Загрузчик replay-манифеста (JSON, формат export_replay_manifest.py): seed, число семестров,
/// правила и packed draws на семестр. Опционально - per-semester scores Python-эталона для сверки.
/// </summary>
public static class LatentManifestLoader
{
    public static LatentManifest Load(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement root = document.RootElement;

        long seed = root.GetProperty("seed").GetInt64();
        int n = root.GetProperty("n").GetInt32();
        var semesters = new List<LatentSemester>(n);
        int index = 0;
        foreach (JsonElement element in root.GetProperty("semesters").EnumerateArray())
        {
            semesters.Add(ParseSemester(element, index));
            index++;
        }

        if (semesters.Count != n)
        {
            throw new InvalidDataException($"Манифест заявляет n={n}, а семестров {semesters.Count}");
        }

        int[]? pythonScores = null;
        bool[]? pythonExpelled = null;
        if (root.TryGetProperty("python_scores", out JsonElement scores))
        {
            pythonScores = scores.EnumerateArray().Select(e => e.GetInt32()).ToArray();
        }

        if (root.TryGetProperty("python_expelled", out JsonElement expelled))
        {
            pythonExpelled = expelled.EnumerateArray().Select(e => e.GetBoolean()).ToArray();
        }

        return new LatentManifest(seed, semesters, pythonScores, pythonExpelled);
    }

    private static LatentSemester ParseSemester(JsonElement element, int index)
    {
        var rules = new List<Domain.AskRuleDescription>(6);
        foreach (JsonElement rule in element.GetProperty("rules").EnumerateArray())
        {
            int i = 0;
            int type = 0;
            int a = -1;
            int b = -1;
            foreach (JsonElement value in rule.EnumerateArray())
            {
                switch (i++)
                {
                    case 0: type = value.GetInt32(); break;
                    case 1: a = value.GetInt32(); break;
                    case 2: b = value.GetInt32(); break;
                }
            }

            rules.Add(type switch
            {
                0 => new Domain.AskRuleDescription(default, Domain.AskRuleKind.Random),
                1 => new Domain.AskRuleDescription(
                    default, Domain.AskRuleKind.DependOnSubject, (Domain.Subject)a),
                2 => new Domain.AskRuleDescription(
                    default, Domain.AskRuleKind.XorSubjects, (Domain.Subject)a, (Domain.Subject)b),
                _ => throw new InvalidDataException($"Семестр {index}: неизвестный тип правила {type}"),
            });
        }

        string base64 = element.GetProperty("draws").GetString()
            ?? throw new InvalidDataException($"Семестр {index}: пустые draws");
        return new LatentSemester(rules, UnpackBits(Convert.FromBase64String(base64)));
    }

    // биты упакованы LSB-first: бит i - это бит (i % 8) байта (i / 8)
    private static bool[] UnpackBits(byte[] packed)
    {
        var bits = new bool[packed.Length * 8];
        for (int i = 0; i < bits.Length; i++)
        {
            bits[i] = (packed[i >> 3] & (1 << (i & 7))) != 0;
        }

        return bits;
    }
}

/// <summary>
/// Replay-манифест: seed генерации и семестры с заранее сохранёнными скрытыми исходами.
/// </summary>
public sealed record LatentManifest(
    long Seed,
    IReadOnlyList<LatentSemester> Semesters,
    int[]? PythonScores,
    bool[]? PythonExpelled);
