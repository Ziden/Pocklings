using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>Restores the actor by a fixed HP amount (<see cref="GambitEffectType.HealFlat"/>).</summary>
public sealed class HealFlatHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.HealFlat;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        int heal = Math.Max(0, effect.Value);
        if (heal <= 0) return;

        var res = ctx.TargetSelectors.Resolve(effect.Target, ctx.ToSelectorContext());
        foreach (int i in res.AllyIndices)
        {
            var ally = ctx.Allies[i];
            if (ally.IsFainted || ally.CurrentHp >= ally.MaxHp) continue;
            int newHp  = Math.Min(ally.MaxHp, ally.CurrentHp + heal);
            int actual = newHp - ally.CurrentHp;
            if (actual <= 0) continue;
            var healed = ally with { CurrentHp = newHp };
            ctx.Allies[i] = healed;
            if (i == ctx.ActorIndex) ctx.Actor = healed;
            ctx.Log.Add(new BattleLogEntry(
                BattleEventType.StatusApplied,
                healed.InstanceId,
                healed.InstanceId,
                ctx.GambitId,
                0,
                $"{healed.Nickname} used {ctx.GambitName}: healed {actual} HP.",
                BattleHitFlags.Heal)
            { Why = ctx.Why });
        }
    }
}
