using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// Fires <see cref="GambitEvent.OnTurnStart"/> gambits for the current actor
/// before anything else happens this turn.
/// </summary>
public sealed class OnTurnStartPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase            => GambitEvent.OnTurnStart;
    public bool        RequiresLiveTarget => true;

    public void Execute(TurnPhaseContext ctx)
    {
        var (actor, _, _) = GambitLogic.ExecuteEvent(
            ctx.Actor, ctx.Allies, ctx.ActorIndex, ctx.Opponents, ctx.TargetIndex,
            GambitEvent.OnTurnStart,
            ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
            ctx.ConditionEvaluators, ctx.TargetSelectors,
            combatPositions: ctx.CombatPositions);
        ctx.Actor = actor;
    }
}
