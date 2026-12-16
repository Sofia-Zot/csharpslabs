using System.Text;
using System.Text.Json;
using SkipMaster.Domain;
using SkipMaster.Simulation;

namespace SkipMaster.Benchmark.Replay;

/// <summary>
/// Экспортёр сгенерированного C#-мира в replay-JSON (формат export_replay_manifest.py):
/// для каждого семестра манифеста - скрытые правила шести преподавателей и случайные draws
/// Random-правил в порядке потребления (день 1..100, предмет 0..5). Спрятанный поток опросов
/// не зависит от стратегии: спрашиваем каждого препода каждый день, как в DayGenerator.
/// </summary>
public static class ManifestExporter
{
    private const int SubjectCount = 6;

    public static void Export(long masterSeed, int count, string outPath)
    {
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var manifest = new SemesterManifest(masterSeed, count);
        using FileStream stream = File.Create(outPath);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false });

        writer.WriteStartObject();
        writer.WriteString("version", "replay-manifest-v1");
        writer.WriteNumber("seed", masterSeed);
        writer.WriteNumber("n", count);
        writer.WriteNumber("days", BatchRunner.DaysInSemester);
        writer.WriteNumber("subjects", SubjectCount);
        writer.WritePropertyName("semesters");
        writer.WriteStartArray();
        for (int i = 0; i < count; i++)
        {
            ExportSemester(manifest, i, writer);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void ExportSemester(SemesterManifest manifest, int index, Utf8JsonWriter writer)
    {
        long seed = manifest.SemesterSeed(index);
        var random = new DefaultRandomSource(unchecked((int)seed));
        IReadOnlyList<Teacher> teachers = new TeacherProvider(new RuleGenerator(random)).Teachers;

        // скрытый поток: весь семестр опросов, записываем каждый жребий Random-правил
        var recorder = new RecordingRandomSource(random);
        YesterdayInfo yesterday = YesterdayInfo.AllNotAsked();
        for (int day = 1; day <= BatchRunner.DaysInSemester; day++)
        {
            var outcomes = new SubjectOutcome[SubjectCount];
            for (int i = 0; i < SubjectCount; i++)
            {
                bool asked = teachers[i].Ask(yesterday, recorder);
                outcomes[i] = new SubjectOutcome((Subject)i, Attended: true, asked);
            }

            yesterday = new YesterdayInfo(outcomes);
        }

        writer.WriteStartObject();
        writer.WriteNumber("semester_seed", seed);
        writer.WritePropertyName("rules");
        writer.WriteStartArray();
        foreach (Teacher teacher in teachers)
        {
            AskRuleDescription description = teacher.DescribeRule();
            writer.WriteStartArray();
            writer.WriteNumberValue((int)description.Kind);
            writer.WriteNumberValue(description.SubjectA.HasValue ? (int)description.SubjectA.Value : -1);
            writer.WriteNumberValue(description.SubjectB.HasValue ? (int)description.SubjectB.Value : -1);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteString("draws", Convert.ToBase64String(PackBits(recorder.Bits)));
        writer.WriteEndObject();
    }

    // биты упакованы LSB-first: бит i - это бит (i % 8) байта (i / 8)
    private static byte[] PackBits(IReadOnlyList<bool> bits)
    {
        var packed = new byte[(bits.Count + 7) / 8];
        for (int i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                packed[i >> 3] |= (byte)(1 << (i & 7));
            }
        }

        return packed;
    }

    // записывает каждый жребий Random-правил; некуда писать - если появится Next в днях
    private sealed class RecordingRandomSource(IRandomSource inner) : IRandomSource
    {
        private readonly List<bool> _bits = new();

        public IReadOnlyList<bool> Bits => _bits;

        public double NextDouble()
        {
            double value = inner.NextDouble();
            _bits.Add(value < 0.5);
            return value;
        }

        public int Next(int maxExclusive)
        {
            throw new InvalidOperationException("Дни не должны потреблять Next - только NextDouble");
        }
    }
}
