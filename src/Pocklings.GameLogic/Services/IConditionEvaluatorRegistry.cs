using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Resolves a <see cref="GambitConditionType"/> to the correct
/// <see cref="IConditionEvaluator"/> and delegates evaluation.
/// </summary>
public interface IConditionEvaluatorRegistry
{
    /// <summary>Returns <c>true</c> when a handler is registered for <paramref name="type"/>.</summary>
    bool CanEvaluate(GambitConditionType type);

    /// <summary>
    /// Evaluates the condition clause. Falls back to <c>false</c> for unknown types.
    /// <paramref name="combatPositions"/> is forwarded to spatial evaluators.
    /// </summary>
    bool Evaluate(
        GambitCondition condition,
        CreatureInstance actor,
        CreatureInstance? target,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null);
}
