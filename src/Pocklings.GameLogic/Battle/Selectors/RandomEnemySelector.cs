using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>RandomEnemy — picks one live opponent at random.</summary>
public sealed class RandomEnemySelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.RandomEnemy;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        var live = Enumerable.Range(0, ctx.Opponents.Count)
            .Where(i => !ctx.Opponents[i].IsFainted)
            .ToArray();
        if (live.Length == 0) return TargetResolution.Empty;

        int chosen = live[ctx.Rng.Next(live.Length)];
        return new(new[] { chosen }, Array.Empty<int>());
    }
}
