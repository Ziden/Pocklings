using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>Restores the actor by a percentage of max HP (<see cref="GambitEffectType.HealPercent"/>).</summary>
public sealed class HealPercentHandler : IEffectHandler
{
    public GambitEffectType EffectType => GambitEffectType.HealPercent;

    public void Execute(GambitEffect effect, EffectContext ctx)
    {
        int pct = Math.Clamp(effect.Value, 1, 100);
        var res = ctx.TargetSelectors.Resolve(effect.Target, ctx.ToSelectorContext());
        foreach (int i in res.AllyIndices)
        {
            var ally = ctx.Allies[i];
            if (ally.IsFainted || ally.CurrentHp >= ally.MaxHp) continue;
            int heal   = Math.Max(1, ally.MaxHp * pct / 100);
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
                $"{healed.Nickname} used {ctx.GambitName}: restored {actual} HP.",
                BattleHitFlags.Heal)
            { Why = ctx.Why });
        }
    }
}
