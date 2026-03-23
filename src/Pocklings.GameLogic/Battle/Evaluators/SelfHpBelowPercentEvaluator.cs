using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Evaluators;

/// <summary>Passes when the actor's HP is below the clause's percent threshold.</summary>
public sealed class SelfHpBelowPercentEvaluator : IConditionEvaluator
{
    public GambitConditionType ConditionType => GambitConditionType.SelfHpBelowPercent;

    public bool Evaluate(GambitCondition condition, CreatureInstance actor, CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null)
        => actor.CurrentHp * 100 < Math.Max(1, actor.MaxHp) * Math.Clamp(condition.Percent, 1, 100);
}
