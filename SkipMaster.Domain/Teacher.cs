namespace SkipMaster.Domain;

/// <summary>
/// Правило внутри, снаружи видно только Ask и описание правила для сохранения.
/// </summary>
public sealed class Teacher(Subject subject, IAskRule rule)
{
    public Subject Subject { get; } = subject;

    public bool Ask(YesterdayInfo yesterday, IRandomSource random)
    {
        return rule.ShouldAsk(yesterday, random);
    }

    public AskRuleDescription DescribeRule()
    {
        return rule.Describe() with { Subject = Subject };
    }
}
