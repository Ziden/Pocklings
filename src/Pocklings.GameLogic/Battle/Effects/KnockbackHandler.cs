using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Effects;

/// <summary>
/// Pushes the target 1 tile away from the actor (<see cref="GambitEffectType.Knockback"/>).
/// Requires <see cref="EffectContext.CombatPositions"/> to be populated.
/// When positions are unavailable the effect is a no-op (safe fallback for hub battles).
/// </summary>
public sealed class KnockbackHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.Knockback;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        if (ctx.CombatPositions is null) return;
        if (!BattleEngine.IsLiveTarget(ctx.Working, ctx.TargetIndex)) return;

        var target    = ctx.Working[ctx.TargetIndex];
        var actorId   = ctx.Actor.InstanceId;
        var targetId  = target.InstanceId;

        if (!ctx.CombatPositions.TryGetValue(actorId, out var actorPos)) return;
        if (!ctx.CombatPositions.TryGetValue(targetId, out var targetPos)) return;

        var newPos = PositionalEffectHelper.StepAway(targetPos, actorPos);
        ctx.CombatPositions[targetId] = newPos;

        PositionalEffectHelper.LogMove(
            targetId,
            newPos,
            $"{target.Nickname} was knocked back to {newPos}!",
            ctx.Log);
    }
}
