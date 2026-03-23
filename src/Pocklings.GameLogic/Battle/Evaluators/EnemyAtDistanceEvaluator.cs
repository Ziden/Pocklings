using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Evaluators;

/// <summary>
/// Passes when the Manhattan distance between actor and target is
/// exactly <see cref="GambitCondition.Percent"/> (used as the distance value).
/// Returns <c>false</c> when no combat positions are available or no live target exists.
/// </summary>
public sealed class EnemyAtDistanceEvaluator : IConditionEvaluator
{
    public GambitConditionType ConditionType => GambitConditionType.EnemyAtDistance;

    public bool Evaluate(
        GambitCondition condition,
        CreatureInstance actor,
        CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null)
    {
        if (target is null || combatPositions is null) return false;
        if (!combatPositions.TryGetValue(actor.InstanceId, out var actorPos)) return false;
        if (!combatPositions.TryGetValue(target.InstanceId, out var targetPos)) return false;
        return actorPos.ManhattanTo(targetPos) == condition.Percent;
    }
}
