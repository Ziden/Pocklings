using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// Fires <see cref="GambitEvent.OnAllyHit"/> gambits on every surviving opponent
/// (other than the attacked target) in reaction to a comrade being struck.
/// Only runs when <see cref="TurnPhaseContext.DealtDamage"/> is <c>true</c>.
/// Refreshes <see cref="TurnPhaseContext.Actor"/> afterwards in case a
/// counter-reaction dealt damage back to the attacker.
/// </summary>
public sealed class OnAllyHitPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase            => GambitEvent.OnAllyHit;
    /// <summary>
    /// Runs even when all targets fainted — surviving opponents may still react
    /// after seeing a fallen comrade.
    /// </summary>
    public bool RequiresLiveTarget => false;

    public void Execute(TurnPhaseContext ctx)
    {
        if (!ctx.DealtDamage) return;

        for (int ai = 0; ai < ctx.Opponents.Count; ai++)
        {
            if (ai == ctx.LastAttackTargetIndex || ctx.Opponents[ai].IsFainted) continue;
            var (reactor, _, _) = GambitLogic.ExecuteEvent(
                ctx.Opponents[ai], ctx.Opponents, ai, ctx.Allies, ctx.ActorIndex,
                GambitEvent.OnAllyHit,
                ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
                ctx.ConditionEvaluators, ctx.TargetSelectors,
                combatPositions: ctx.CombatPositions);
            ctx.Opponents[ai] = reactor;
        }

        // Refresh actor: a counter-reaction may have dealt damage to it.
        ctx.Actor = ctx.Allies[ctx.ActorIndex];
    }
}
