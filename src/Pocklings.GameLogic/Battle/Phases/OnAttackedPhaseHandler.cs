using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// Fires <see cref="GambitEvent.OnAttacked"/> on the creature that was just
/// hit during the <see cref="OnAttackPhaseHandler"/> phase.
///
/// This allows a defender to counter-attack or trigger a reaction gambit
/// in response to being struck. In the GDD tutorial, Enemy0's counter-attack
/// is blocked by the Starter's Knockback — the gambit fires but the target
/// is now out of melee range, so the damage phase finds no valid target.
///
/// Only runs when <see cref="TurnPhaseContext.DealtDamage"/> is <c>true</c>
/// and <see cref="TurnPhaseContext.LastAttackTargetIndex"/> points to a live creature.
/// </summary>
public sealed class OnAttackedPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase             => GambitEvent.OnAttacked;
    public bool        RequiresLiveTarget => false;

    public void Execute(TurnPhaseContext ctx)
    {
        if (!ctx.DealtDamage) return;

        int ti = ctx.LastAttackTargetIndex;
        if (ti < 0 || ti >= ctx.Opponents.Count) return;
        if (ctx.Opponents[ti].IsFainted) return;

        // The attacked creature fires its OnAttacked gambits.
        // Its "allies" are the opponents list; its "enemies" are the attacker's allies.
        var (reactor, _, _) = GambitLogic.ExecuteEvent(
            ctx.Opponents[ti], ctx.Opponents, ti, ctx.Allies, ctx.ActorIndex,
            GambitEvent.OnAttacked,
            ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
            ctx.ConditionEvaluators, ctx.TargetSelectors,
            combatPositions: ctx.CombatPositions);
        ctx.Opponents[ti] = reactor;

        // Refresh the original actor in case a reaction dealt damage back.
        ctx.Actor = ctx.Allies[ctx.ActorIndex];
    }
}
