using System;
using System.Collections.Generic;
using System.Linq;
using SkipMaster.Domain;
using SkipMaster.Domain.Rules;

namespace SkipMaster.Simulation;

/// <summary>
/// Шесть преподавателей, каждому на семестр - случайное правило. Умеет собираться обратно из снимка.
/// </summary>
public sealed class TeacherProvider
{
    public IReadOnlyList<Teacher> Teachers { get; }

    public TeacherProvider(IAskRuleGenerator ruleGenerator)
        : this(Enum.GetValues<Subject>()
            .Select(subject => new Teacher(subject, ruleGenerator.Generate()))
            .ToArray())
    {
    }

    private TeacherProvider(IReadOnlyList<Teacher> teachers)
    {
        Teachers = teachers;
    }

    public static TeacherProvider FromRules(IReadOnlyList<AskRuleDescription> rules)
    {
        // порядок важен - день лежит массивами по индексу предмета
        return new TeacherProvider(rules
            .OrderBy(rule => (int)rule.Subject)
            .Select(rule => new Teacher(rule.Subject, AskRuleFactory.Create(rule)))
            .ToArray());
    }
}
