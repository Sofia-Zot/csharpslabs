using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SkipMaster.Benchmark;

/// <summary>
/// Сохраняет отчет серии в logs/ решения: CSV (одна строка на семестр) и JSON (метрики и манифест).
/// </summary>
public static class BatchLogWriter
{
    public static BatchLogPaths Write(BatchReport report, string logsDirectory)
    {
        ArgumentNullException.ThrowIfNull(report);
        Directory.CreateDirectory(logsDirectory);

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
        string csvPath = Path.Combine(logsDirectory, $"{stamp}_batch.csv");
        string jsonPath = Path.Combine(logsDirectory, $"{stamp}_batch.json");

        WriteCsv(report, csvPath);
        WriteJson(report, jsonPath);
        return new BatchLogPaths(csvPath, jsonPath);
    }

    private static void WriteCsv(BatchReport report, string path)
    {
        var builder = new StringBuilder();
        builder.AppendLine("candidate,semester_index,seed,score,exploded,expel_day,days_completed");
        foreach (string candidate in report.CandidateNames)
        {
            foreach (PerSemesterResult result in report.ResultsOf(candidate))
            {
                builder.AppendLine(string.Join(',',
                    candidate,
                    result.SemesterIndex.ToString(CultureInfo.InvariantCulture),
                    result.Seed.ToString(CultureInfo.InvariantCulture),
                    result.Score.ToString(CultureInfo.InvariantCulture),
                    result.Exploded ? "1" : "0",
                    result.ExpelDay.ToString(CultureInfo.InvariantCulture),
                    result.DaysCompleted.ToString(CultureInfo.InvariantCulture)));
            }
        }

        File.WriteAllText(path, builder.ToString());
    }

    private static void WriteJson(BatchReport report, string path)
    {
        var candidates = report.CandidateNames.Select(name => new
        {
            name,
            elapsedSeconds = report.ElapsedOf(name).TotalSeconds,
            metrics = report.MetricsOf(name),
            semesters = report.ResultsOf(name),
        });

        var payload = new
        {
            version = "batch-v1",
            daysInSemester = BatchRunner.DaysInSemester,
            manifest = new
            {
                report.Manifest.MasterSeed,
                report.Manifest.Count,
                seedDerivation = "splitmix64(master, index)",
            },
            candidates,
        };

        File.WriteAllText(
            path,
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
    }
}

/// <summary>
/// Пути записанных файлов отчета серии.
/// </summary>
public sealed record BatchLogPaths(string CsvPath, string JsonPath);
