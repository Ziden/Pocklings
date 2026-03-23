using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Evaluates a single <see cref="GambitConditionType"/> clause.
/// <para>
/// To add a new condition type: add an enum value to <see cref="GambitConditionType"/>,
/// implement this interface, and register it.
/// <see cref="BattleEngine"/> never needs to be opened.
/// </para>
/// </summary>
public interface IConditionEvaluator
{
    /// <summary>The condition type this evaluator handles.</summary>
    GambitConditionType ConditionType { get; }

    /// <summary>
    /// Returns <c>true</c> if the clause passes for the given actor/target state.
    /// <paramref name="target"/> may be <c>null</c> when no live target exists.
    /// <paramref name="combatPositions"/> maps InstanceId → GridPos for spatial conditions;
    /// non-spatial evaluators may ignore it.
    /// </summary>
    bool Evaluate(
        GambitCondition condition,
        CreatureInstance actor,
        CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null);
}
