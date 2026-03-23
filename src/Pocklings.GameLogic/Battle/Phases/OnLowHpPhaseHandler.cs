using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// Fires <see cref="GambitEvent.OnLowHp"/> gambits when the actor's HP is
/// below the threshold defined on the gambit's condition.
/// </summary>
public sealed class OnLowHpPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase            => GambitEvent.OnLowHp;
    public bool        RequiresLiveTarget => true;

    public void Execute(TurnPhaseContext ctx)
    {
        var (actor, _, _) = GambitLogic.ExecuteEvent(
            ctx.Actor, ctx.Allies, ctx.ActorIndex, ctx.Opponents, ctx.TargetIndex,
            GambitEvent.OnLowHp,
            ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
            ctx.ConditionEvaluators, ctx.TargetSelectors,
            combatPositions: ctx.CombatPositions);
        ctx.Actor = actor;
    }
}
