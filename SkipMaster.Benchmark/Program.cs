using SkipMaster.Benchmark;
using SkipMaster.Benchmark.Replay;
using SkipMaster.Strategies;

// replay-режим: dotnet run --project SkipMaster.Benchmark -- replay <manifest.json>
// Проигрывает заранее сохранённые семестры манифеста заданными кандидатами и печатает метрики;
// если в манифесте есть python_scores - сверяет per-semester баллы с Python-эталоном.
// Основной batch-режим (генерация из seed'ов) живёт в меню SkipMaster.StudentClient.
if (args.Length == 2 && args[0] == "replay")
{
    return ReplayCommand.Run(args[1]);
}

// экспорт сгенерированного мира в replay-JSON: dotnet run --project SkipMaster.Benchmark -- export <masterSeed> <n> <out.json>
if (args.Length == 4 && args[0] == "export")
{
    return ExportCommand.Run(args[1], args[2], args[3]);
}

Console.Error.WriteLine("использование: replay <manifest.json> | export <masterSeed> <n> <out.json>");
return 1;

internal static class ExportCommand
{
    public static int Run(string masterSeed, string count, string outPath)
    {
        if (!long.TryParse(masterSeed, out long seed))
        {
            Console.Error.WriteLine($"мастер-сид должен быть целым числом, а не '{masterSeed}'");
            return 1;
        }

        if (!int.TryParse(count, out int n) || n <= 0)
        {
            Console.Error.WriteLine($"число семестров должно быть положительным целым, а не '{count}'");
            return 1;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        ManifestExporter.Export(seed, n, outPath);
        watch.Stop();
        Console.WriteLine($"экспортировано семестров: {n}, master seed {seed}, {watch.Elapsed.TotalSeconds:F1} с -> {outPath}");
        return 0;
    }
}

internal static class ReplayCommand
{
    public static int Run(string manifestPath)
    {
        LatentManifest manifest = LatentManifestLoader.Load(manifestPath);
        var candidates = new[] { new BatchCandidate("f2a", () => new BayesTerminalStrategy()) };

        var watch = System.Diagnostics.Stopwatch.StartNew();
        BatchReport report = new BatchRunner().RunReplay(manifest, candidates);
        watch.Stop();

        CandidateMetrics metrics = report.MetricsOf("f2a");
        IReadOnlyList<PerSemesterResult> results = report.ResultsOf("f2a");

        Console.WriteLine($"манифест: seed {manifest.Seed}, семестров {results.Count}, загрузка+прогон {watch.Elapsed.TotalSeconds:F1} с");
        Console.WriteLine(metrics.ToDisplayString("f2a", report.ElapsedOf("f2a")));

        if (manifest.PythonScores != null)
        {
            CompareWithPython(results, manifest.PythonScores, manifest.PythonExpelled);
        }

        return 0;
    }

    private static void CompareWithPython(
        IReadOnlyList<PerSemesterResult> results, int[] pythonScores, bool[]? pythonExpelled)
    {
        int mismatches = 0;
        int firstMismatch = -1;
        for (int i = 0; i < results.Count; i++)
        {
            if (results[i].Score != pythonScores[i])
            {
                mismatches++;
                if (firstMismatch < 0)
                {
                    firstMismatch = i;
                }
            }
        }

        Console.WriteLine(
            $"сверка с Python-эталоном: несовпадений {mismatches}/{results.Count}" +
            (firstMismatch >= 0 ? $", первое на семестре {firstMismatch}" : ", действия идентичны"));

        if (pythonExpelled != null)
        {
            Console.WriteLine($"вылеты: C# {results.Count(r => r.Exploded)}, Python {pythonExpelled.Count(e => e)}");
        }
    }
}
