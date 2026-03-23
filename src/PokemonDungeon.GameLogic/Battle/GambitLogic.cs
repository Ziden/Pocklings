using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Centralized gambit execution and rule-sheet resolution.
/// Keeps gambit checks, condition gates, and meta-ref lookup in one place.
/// </summary>
public static class GambitLogic
{
    internal static (CreatureInstance Actor, List<CreatureInstance> Opponents, bool DealtDamage) ExecuteEvent(
        CreatureInstance actor,
        List<CreatureInstance> allies,
        int actorIndex,
        List<CreatureInstance> opponents,
        int targetIndex,
        GambitEvent triggerEvent,
        DeterministicRng rng,
        List<BattleLogEntry> log,
        IGambitCatalog gambitCatalog,
        IEffectHandlerRegistry effectHandlers,
        IConditionEvaluatorRegistry conditionEvaluators,
        ITargetSelectorRegistry targetSelectors,
        Dictionary<string, GridPos>? combatPositions = null)
    {
        bool dealtDamage = false;
        var working = opponents;

        foreach (var slot in actor.RuleSheet.Slots)
        {
            if (!slot.Enabled) continue;
            if (slot.Phase != triggerEvent) continue;
            if (!EvalRuleCondition(slot.Condition, actor, opponents, targetIndex)) continue;

            var gambitId = ResolveGambitRef(slot.GambitRef, actor, gambitCatalog);
            if (gambitId is null) continue;

            var gambit = gambitCatalog.Get(gambitId);
            if (gambit.Id == "none") continue;

            // Skip if the actor lacks the energy to use this gambit.
            if (gambit.EnergyCost > 0 && actor.CurrentEnergy < gambit.EnergyCost) continue;

            if (!slot.Force)
            {
                var condTarget = IsLiveTarget(working, targetIndex) ? working[targetIndex] : null;
                if (!ConditionMet(gambit, actor, condTarget, conditionEvaluators, combatPositions)) continue;
            }

            var why = new ActionExplanation(
                GambitId: gambit.Id,
                GambitName: gambit.Name,
                GambitDescription: gambit.Description,
                TriggerEvent: gambit.Event);

            int logCountBefore = log.Count;

            foreach (var effect in gambit.Effects)
            {
                int chance = Math.Clamp(effect.ChancePercent, 0, 100);
                if (chance < 100 && rng.Next(100) >= chance)
                    continue;

                if (!effectHandlers.CanHandle(effect.Type)) continue;

                var ctx = new EffectContext
                {
                    Actor = actor,
                    Allies = allies,
                    ActorIndex = actorIndex,
                    Working = working,
                    TargetIndex = targetIndex,
                    Rng = rng,
                    Log = log,
                    Why = why,
                    TargetSelectors = targetSelectors,
                    GambitId = gambit.Id,
                    GambitName = gambit.Name,
                    CombatPositions = combatPositions,
                };

                effectHandlers.Get(effect.Type).Execute(effect, ctx);
                actor = ctx.Actor;
                if (ctx.DealtDamage) dealtDamage = true;
            }

            // Deduct energy when the gambit actually fired (produced at least one log entry).
            if (gambit.EnergyCost > 0 && log.Count > logCountBefore)
                actor = actor with { CurrentEnergy = Math.Max(0, actor.CurrentEnergy - gambit.EnergyCost) };

            // stopPropagation: once an exclusive gambit fires any effect the chain is
            // consumed and subsequent gambits for this event phase are skipped.
            if (gambit.Exclusive && log.Count > logCountBefore) break;
        }

        return (actor, working, dealtDamage);
    }

    /// <summary>
    /// Evaluates a gambit's condition gate. Supports both the legacy single-clause
    /// <see cref="GambitDefinition.Condition"/> and the composite
    /// <see cref="GambitDefinition.ConditionGroup"/> (which takes priority when set).
    /// </summary>
    internal static bool ConditionMet(
        GambitDefinition gambit, CreatureInstance actor, CreatureInstance? target,
        IConditionEvaluatorRegistry evaluators,
        Dictionary<string, GridPos>? combatPositions = null)
    {
        // Composite group takes priority over the legacy single-clause field.
        if (gambit.ConditionGroup is { } group)
        {
            return group.Combinator switch
            {
                // All: every clause must pass. Empty list => true (identity of AND).
                ConditionCombinator.All => group.Clauses.All(c => EvalClause(c, actor, target, evaluators, combatPositions)),
                // Any: at least one clause must pass. Empty list => false (identity of OR).
                ConditionCombinator.Any => group.Clauses.Count > 0 &&
                                           group.Clauses.Any(c => EvalClause(c, actor, target, evaluators, combatPositions)),
                // None: no clause may pass. Empty list => true.
                ConditionCombinator.None => group.Clauses.All(c => !EvalClause(c, actor, target, evaluators, combatPositions)),
                _ => false,
            };
        }

        return EvalClause(gambit.Condition, actor, target, evaluators, combatPositions);
    }

    /// <summary>
    /// Evaluates the actor's rule sheet top-to-bottom and returns the gambit ID to
    /// force-execute on this attack turn, or <c>null</c> if no slot matched.
    /// </summary>
    internal static string? EvaluateRuleSheet(
        CreatureInstance actor,
        List<CreatureInstance> opponents,
        int targetIndex,
        IGambitCatalog gambitCatalog)
    {
        var sheet = actor.RuleSheet;
        foreach (var slot in sheet.Slots)
        {
            if (!slot.Enabled) continue;
            if (!EvalRuleCondition(slot.Condition, actor, opponents, targetIndex)) continue;
            var resolved = ResolveGambitRef(slot.GambitRef, actor, gambitCatalog);
            if (resolved is not null) return resolved;
        }

        return null;
    }

    internal static bool EvalRuleCondition(
        RuleCondition cond,
        CreatureInstance actor,
        List<CreatureInstance> opponents,
        int targetIndex)
    {
        return cond.Type switch
        {
            RuleConditionType.Always => true,
            RuleConditionType.SelfHpBelowPercent =>
                actor.MaxHp > 0 && actor.CurrentHp * 100 / actor.MaxHp < cond.Percent,
            RuleConditionType.TargetHasStatus =>
                IsLiveTarget(opponents, targetIndex) &&
                (cond.StatusFilter is null
                    ? opponents[targetIndex].Status != StatusEffect.None
                    : opponents[targetIndex].Status == cond.StatusFilter),
            RuleConditionType.IsOutnumbered =>
                opponents.Count(c => !c.IsFainted) > 1,
            _ => false,
        };
    }

    /// <summary>
    /// Resolves a meta-reference or literal gambit ID from a rule slot.
    /// Returns <c>null</c> when no matching gambit exists.
    /// </summary>
    internal static string? ResolveGambitRef(
        string gambitRef,
        CreatureInstance actor,
        IGambitCatalog gambitCatalog)
    {
        // Pool = Force=false literal slots (set by BuildDefaultSheet), searched in sheet order.
        var pool = actor.RuleSheet.Slots
            .Where(s => !s.Force && !s.GambitRef.StartsWith('_'));

        if (gambitRef == "_damage_any")
        {
            foreach (var s in pool)
            {
                var g = gambitCatalog.Get(s.GambitRef);
                if (g.Id == "none") continue;
                if (g.Effects.Any(e => e.Type is GambitEffectType.DamageFlat))
                    return g.Id;
            }
            return null;
        }

        if (gambitRef == "_heal_any")
        {
            foreach (var s in pool)
            {
                var g = gambitCatalog.Get(s.GambitRef);
                if (g.Id == "none") continue;
                if (g.Effects.Any(e => e.Type is GambitEffectType.HealFlat or GambitEffectType.HealPercent))
                    return g.Id;
            }
            return null;
        }

        if (gambitRef == "_status_any")
        {
            foreach (var s in pool)
            {
                var g = gambitCatalog.Get(s.GambitRef);
                if (g.Id == "none") continue;
                if (g.Effects.Any(e => e.Type == GambitEffectType.ApplyStatus))
                    return g.Id;
            }
            return null;
        }

        // Literal gambit ID - returns it only if the catalog knows it.
        var literal = gambitCatalog.Get(gambitRef);
        return literal.Id != "none" ? literal.Id : null;
    }

    /// <summary>
    /// Evaluates a single leaf <see cref="GambitCondition"/> clause via the
    /// <see cref="IConditionEvaluatorRegistry"/>. Unknown types return <c>false</c>.
    /// </summary>
    private static bool EvalClause(
        GambitCondition condition, CreatureInstance actor, CreatureInstance? target,
        IConditionEvaluatorRegistry evaluators,
        Dictionary<string, GridPos>? combatPositions = null)
        => evaluators.Evaluate(condition, actor, target, combatPositions);

    private static bool IsLiveTarget(IReadOnlyList<CreatureInstance> targets, int index)
        => index >= 0 && index < targets.Count && !targets[index].IsFainted;
}
