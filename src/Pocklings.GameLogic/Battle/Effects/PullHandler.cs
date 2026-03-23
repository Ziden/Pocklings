using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Effects;

/// <summary>
/// Pulls the target 1 tile closer to the actor (<see cref="GambitEffectType.Pull"/>).
/// Requires <see cref="EffectContext.CombatPositions"/> to be populated.
/// When positions are unavailable the effect is a no-op.
/// </summary>
public sealed class PullHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.Pull;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        if (ctx.CombatPositions is null) return;
        if (!BattleEngine.IsLiveTarget(ctx.Working, ctx.TargetIndex)) return;

        var target   = ctx.Working[ctx.TargetIndex];
        var actorId  = ctx.Actor.InstanceId;
        var targetId = target.InstanceId;

        if (!ctx.CombatPositions.TryGetValue(actorId, out var actorPos)) return;
        if (!ctx.CombatPositions.TryGetValue(targetId, out var targetPos)) return;

        var newPos = PositionalEffectHelper.StepToward(targetPos, actorPos);
        ctx.CombatPositions[targetId] = newPos;

        PositionalEffectHelper.LogMove(
            targetId,
            newPos,
            $"{target.Nickname} was pulled toward {ctx.Actor.Nickname} to {newPos}!",
            ctx.Log);
    }
}
