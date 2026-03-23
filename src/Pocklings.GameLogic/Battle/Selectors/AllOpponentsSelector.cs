using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>AllOpponents — every live opponent.</summary>
public sealed class AllOpponentsSelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.AllOpponents;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        var indices = Enumerable.Range(0, ctx.Opponents.Count)
            .Where(i => !ctx.Opponents[i].IsFainted)
            .ToArray();
        return new(indices, Array.Empty<int>());
    }
}
