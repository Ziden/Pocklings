using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Evaluators;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle.Registries;

/// <summary>
/// Dictionary-backed <see cref="IConditionEvaluatorRegistry"/>.
/// </summary>
public sealed class ConditionEvaluatorRegistry : IConditionEvaluatorRegistry
{
    private readonly Dictionary<GambitConditionType, IConditionEvaluator> _evaluators;

    public ConditionEvaluatorRegistry(IEnumerable<IConditionEvaluator> evaluators)
    {
        _evaluators = evaluators.ToDictionary(e => e.ConditionType);
    }

    public bool CanEvaluate(GambitConditionType type) => _evaluators.ContainsKey(type);

    public bool Evaluate(
        GambitCondition condition,
        CreatureInstance actor,
        CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null)
    {
        if (_evaluators.TryGetValue(condition.Type, out var e))
            return e.Evaluate(condition, actor, target, combatPositions);
        // Unknown condition types are treated as failing (safe default).
        return false;
    }
}

/// <summary>Factory for the built-in set of condition evaluators.</summary>
public static class BuiltInConditionEvaluators
{
    public static IReadOnlyList<IConditionEvaluator> All { get; } =
    [
        new AlwaysEvaluator(),
        new SelfHpBelowPercentEvaluator(),
        new TargetHasStatusEvaluator(),
        new EnemyNearEvaluator(),
        new EnemyFarEvaluator(),
        new EnemyAtDistanceEvaluator(),
    ];

    public static IConditionEvaluatorRegistry CreateRegistry()
        => new ConditionEvaluatorRegistry(All);
}
