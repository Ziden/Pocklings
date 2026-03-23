using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Phases;

/// <summary>
/// The primary attack phase:
/// <list type="number">
///   <item>Evaluates the actor's Rule Sheet (if any) to pick a forced gambit.</item>
///   <item>Fires <see cref="GambitEvent.OnAttack"/> gambits.</item>
///   <item>Falls back to a basic strike when no gambit dealt damage.</item>
/// </list>
/// Sets <see cref="TurnPhaseContext.DealtDamage"/> and
/// <see cref="TurnPhaseContext.LastAttackTargetIndex"/> for downstream phases.
/// </summary>
public sealed class OnAttackPhaseHandler : ITurnPhaseHandler
{
    public GambitEvent Phase            => GambitEvent.OnAttack;
    public bool        RequiresLiveTarget => true;

    public void Execute(TurnPhaseContext ctx)
    {
        ctx.LastAttackTargetIndex = ctx.TargetIndex;

        var (actor, _, dealtDamage) = GambitLogic.ExecuteEvent(
            ctx.Actor, ctx.Allies, ctx.ActorIndex, ctx.Opponents, ctx.TargetIndex,
            GambitEvent.OnAttack,
            ctx.Rng, ctx.Log, ctx.GambitCatalog, ctx.EffectHandlers,
            ctx.ConditionEvaluators, ctx.TargetSelectors,
            combatPositions: ctx.CombatPositions);
        ctx.Actor = actor;
        ctx.DealtDamage = dealtDamage;
    }
}
