using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>
/// LowestHpAlly — the living ally (including actor) with the lowest HP ratio.
/// </summary>
public sealed class LowestHpAllySelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.LowestHpAlly;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        int best  = -1;
        float min = float.MaxValue;
        for (int i = 0; i < ctx.Allies.Count; i++)
        {
            if (ctx.Allies[i].IsFainted) continue;
            float ratio = (float)ctx.Allies[i].CurrentHp / Math.Max(1, ctx.Allies[i].MaxHp);
            if (ratio < min) { min = ratio; best = i; }
        }
        return best >= 0
            ? new(Array.Empty<int>(), new[] { best })
            : TargetResolution.Empty;
    }
}
