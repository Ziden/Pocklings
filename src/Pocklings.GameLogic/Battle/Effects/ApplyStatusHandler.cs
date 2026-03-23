using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>Applies a status effect to Target or AllOpponents (<see cref="GambitEffectType.ApplyStatus"/>).</summary>
public sealed class ApplyStatusHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.ApplyStatus;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        if (!effect.Status.HasValue) return;

        var res = ctx.TargetSelectors.Resolve(effect.Target, ctx.ToSelectorContext());
        foreach (int i in res.OpponentIndices)
        {
            if (!BattleEngine.IsLiveTarget(ctx.Working, i)) continue;
            var t = ctx.Working[i];
            if (t.Status != StatusEffect.None) continue;
            ctx.Working[i] = BattleEngine.ApplyStatus(
                ctx.Actor, t, effect.Status.Value, ctx.GambitId, ctx.Rng, ctx.Why, ctx.Log);
        }
    }
}
