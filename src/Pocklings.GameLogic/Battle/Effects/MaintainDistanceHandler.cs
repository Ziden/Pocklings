using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Effects;

/// <summary>
/// Moves the actor 1 tile to maintain exactly <see cref="GambitEffect.Value"/> tiles
/// of distance from the target (<see cref="GambitEffectType.MaintainDistance"/>).
/// <list type="bullet">
///   <item>If current distance &lt; Value -> step away.</item>
///   <item>If current distance &gt; Value -> step toward.</item>
///   <item>If at exactly Value -> no movement.</item>
/// </list>
/// Typically used on <see cref="GambitEvent.OnTurnStart"/> so a ranged creature
/// stays at its optimal firing range.
/// Requires <see cref="EffectContext.CombatPositions"/> to be populated.
/// When positions are unavailable the effect is a no-op.
/// </summary>
public sealed class MaintainDistanceHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.MaintainDistance;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        if (ctx.CombatPositions is null) return;
        if (!BattleEngine.IsLiveTarget(ctx.Working, ctx.TargetIndex)) return;

        int desired = Math.Max(1, effect.Value);
        var actorId = ctx.Actor.InstanceId;
        var targetId = ctx.Working[ctx.TargetIndex].InstanceId;

        if (!ctx.CombatPositions.TryGetValue(actorId, out var actorPos)) return;
        if (!ctx.CombatPositions.TryGetValue(targetId, out var targetPos)) return;

        int current = actorPos.ManhattanTo(targetPos);
        if (current == desired) return;

        GridPos newPos = current < desired
            ? PositionalEffectHelper.StepAway(actorPos, targetPos)
            : PositionalEffectHelper.StepToward(actorPos, targetPos);

        ctx.CombatPositions[actorId] = newPos;

        PositionalEffectHelper.LogMove(
            actorId,
            newPos,
            $"{ctx.Actor.Nickname} repositioned to maintain distance (want {desired}, was {current}) -> {newPos}.",
            ctx.Log);
    }
}
