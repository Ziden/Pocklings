using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Evaluators;

/// <summary>Passes when the current target already has the specified status.</summary>
public sealed class TargetHasStatusEvaluator : IConditionEvaluator
{
    public GambitConditionType ConditionType => GambitConditionType.TargetHasStatus;

    public bool Evaluate(GambitCondition condition, CreatureInstance actor, CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null)
        => target != null && condition.StatusFilter.HasValue && target.Status == condition.StatusFilter.Value;
}
