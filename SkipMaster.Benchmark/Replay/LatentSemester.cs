using SkipMaster.Domain;
using SkipMaster.Simulation;

namespace SkipMaster.Benchmark.Replay;

/// <summary>
/// Один семестр replay-манифеста: правила шести преподавателей и скрытые draws Random-правил
/// в порядке потребления (день 1..100, предмет 0..5).
/// </summary>
public sealed class LatentSemester
{
    public LatentSemester(IReadOnlyList<AskRuleDescription> rules, bool[] draws)
    {
        if (rules.Count != 6)
        {
            throw new ArgumentException($"В семестре должно быть шесть правил, а не {rules.Count}", nameof(rules));
        }

        Rules = rules;
        Draws = draws;
    }

    public IReadOnlyList<AskRuleDescription> Rules { get; }

    public bool[] Draws { get; }

    public TeacherProvider CreateTeachers()
    {
        return TeacherProvider.FromRules(Rules);
    }
}
