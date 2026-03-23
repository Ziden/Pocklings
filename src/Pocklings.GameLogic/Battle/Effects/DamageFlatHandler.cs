using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>Deals a fixed damage value to Target or AllOpponents (<see cref="GambitEffectType.DamageFlat"/>).</summary>
public sealed class DamageFlatHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.DamageFlat;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        var res = ctx.TargetSelectors.Resolve(effect.Target, ctx.ToSelectorContext());
        foreach (int i in res.OpponentIndices)
        {
            if (!BattleEngine.IsLiveTarget(ctx.Working, i)) continue;
            int raw = Math.Max(1, effect.Value);
            // Respect per-creature damage multiplier set by floor-band scaling.
            if (ctx.Actor.DamageMultiplierPercent != 100)
                raw = Math.Max(1, raw * ctx.Actor.DamageMultiplierPercent / 100);
            ctx.Working[i] = BattleEngine.ApplyDamageAndLog(
                ctx.Actor, ctx.Working[i], raw,
                moveId: ctx.GambitId, hitFlags: BattleHitFlags.None,
                why: ctx.Why, log: ctx.Log);
            ctx.DealtDamage = true;
        }
    }
}
