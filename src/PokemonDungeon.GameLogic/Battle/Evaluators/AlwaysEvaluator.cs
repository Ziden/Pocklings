using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Evaluators;

/// <summary>Always passes regardless of game state.</summary>
public sealed class AlwaysEvaluator : IConditionEvaluator
{
    public GambitConditionType ConditionType => GambitConditionType.Always;
    public bool Evaluate(GambitCondition condition, CreatureInstance actor, CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null) => true;
}
