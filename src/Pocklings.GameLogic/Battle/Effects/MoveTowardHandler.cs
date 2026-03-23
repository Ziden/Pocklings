using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Effects;

/// <summary>
/// Moves the actor 1 tile toward the target (<see cref="GambitEffectType.MoveToward"/>).
/// Typically used on <see cref="GambitEvent.OnTurnStart"/> so a melee creature
/// closes distance before attacking.
/// Requires <see cref="EffectContext.CombatPositions"/> to be populated.
/// When positions are unavailable the effect is a no-op.
/// </summary>
public sealed class MoveTowardHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.MoveToward;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        if (ctx.CombatPositions is null) return;
        if (!BattleEngine.IsLiveTarget(ctx.Working, ctx.TargetIndex)) return;

        var actorId  = ctx.Actor.InstanceId;
        var targetId = ctx.Working[ctx.TargetIndex].InstanceId;

        if (!ctx.CombatPositions.TryGetValue(actorId, out var actorPos)) return;
        if (!ctx.CombatPositions.TryGetValue(targetId, out var targetPos)) return;

        var newPos = PositionalEffectHelper.StepToward(actorPos, targetPos);
        ctx.CombatPositions[actorId] = newPos;

        PositionalEffectHelper.LogMove(
            actorId,
            newPos,
            $"{ctx.Actor.Nickname} moved toward {ctx.Working[ctx.TargetIndex].Nickname} to {newPos}.",
            ctx.Log);
    }
}
