using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkipMaster.Benchmark;

namespace SkipMaster.StudentClient.Batch;

/// <summary>
/// Режим серии семестров из стартового меню: in-process прогон без сервисов, базы и оркестрации.
/// Результаты печатаются в консоль и сохраняются в logs/ решения (CSV + JSON).
/// </summary>
public static class BatchModeRunner
{
    // внутренний рабочий seed интерактивных серий; исследовательские seed'а прототипа и test 410003 не используются
    public const long DefaultMasterSeed = 610001;

    public static Task<BatchReport> RunAsync(int semesters, CancellationToken cancellationToken)
    {
        if (semesters <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(semesters));
        }

        var manifest = new SemesterManifest(DefaultMasterSeed, semesters);
        var runner = new BatchRunner();
        bool verboseDays = semesters == 1;
        int progressStep = Math.Max(1, semesters / 20);

        runner.DayCallback = info =>
        {
            if (verboseDays)
            {
                Console.WriteLine($"День {info.Day}/{BatchRunner.DaysInSemester}: удовольствие {info.TotalPleasure}");
            }
            else if (info.Day == 1 && info.SemesterIndex % progressStep == 0)
            {
                Console.WriteLine($"Семестр {info.SemesterIndex + 1}/{semesters}...");
            }
        };

        BatchReport report = runner.Run(manifest, StrategyRegistry.Defaults(), cancellationToken);

        Console.WriteLine();
        Console.WriteLine($"Манифест: master seed {manifest.MasterSeed}, семестров {manifest.Count}");
        foreach (string candidate in report.CandidateNames)
        {
            Console.WriteLine(report.MetricsOf(candidate).ToDisplayString(candidate, report.ElapsedOf(candidate)));
        }

        BatchLogPaths paths = BatchLogWriter.Write(report, LogsDirectory());
        Console.WriteLine($"Логи серии: {paths.CsvPath} и {paths.JsonPath}");
        return Task.FromResult(report);
    }

    private static string LogsDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SkipMaster.sln")))
            {
                return Path.Combine(directory.FullName, "logs");
            }

            directory = directory.Parent;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), "logs");
    }
}
