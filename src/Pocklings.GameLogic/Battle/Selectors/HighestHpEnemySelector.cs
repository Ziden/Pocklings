using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>HighestHpEnemy — the live opponent with the highest absolute HP.</summary>
public sealed class HighestHpEnemySelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.HighestHpEnemy;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        int best = -1;
        int max  = -1;
        for (int i = 0; i < ctx.Opponents.Count; i++)
        {
            if (ctx.Opponents[i].IsFainted) continue;
            if (ctx.Opponents[i].CurrentHp > max) { max = ctx.Opponents[i].CurrentHp; best = i; }
        }
        return best >= 0
            ? new(new[] { best }, Array.Empty<int>())
            : TargetResolution.Empty;
    }
}
