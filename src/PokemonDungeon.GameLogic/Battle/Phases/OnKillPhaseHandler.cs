using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// Fires <see cref="GambitEvent.OnKill"/> gambits when the primary attack target
/// has fainted. Runs even after all opponents are down so that chain-kill
/// effects (e.g. <c>collapse_shock</c>) can still trigger.
/// </summary>
public sealed class OnKillPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase            => GambitEvent.OnKill;
    /// <summary>
    /// Does not require a live target — the kill target is already dead,
    /// that's the whole point of this phase.
    /// </summary>
    public bool RequiresLiveTarget => false;

    public void Execute(TurnPhaseContext ctx)
    {
        int ti = ctx.LastAttackTargetIndex;
        if (ti < 0 || ti >= ctx.Opponents.Count) return;
        if (!ctx.Opponents[ti].IsFainted) return;

        var (actor, _, _) = GambitLogic.ExecuteEvent(
            ctx.Actor, ctx.Allies, ctx.ActorIndex, ctx.Opponents, ti,
            GambitEvent.OnKill,
            ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
            ctx.ConditionEvaluators, ctx.TargetSelectors,
            combatPositions: ctx.CombatPositions);
        ctx.Actor = actor;
    }
}
