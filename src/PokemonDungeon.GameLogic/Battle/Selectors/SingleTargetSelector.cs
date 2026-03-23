using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>
/// Target — the single pre-computed best opponent (default: lowest HP).
/// Returns an empty list if <see cref="TargetSelectorContext.DefaultTargetIndex"/> is invalid.
/// </summary>
public sealed class SingleTargetSelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.Target;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        int ti = ctx.DefaultTargetIndex;
        bool live = ti >= 0 && ti < ctx.Opponents.Count && !ctx.Opponents[ti].IsFainted;
        return live
            ? new(new[] { ti }, Array.Empty<int>())
            : TargetResolution.Empty;
    }
}
