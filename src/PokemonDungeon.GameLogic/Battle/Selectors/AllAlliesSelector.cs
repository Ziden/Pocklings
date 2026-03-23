using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>AllAllies — every live ally (including the actor).</summary>
public sealed class AllAlliesSelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.AllAllies;

    public TargetResolution Resolve(TargetSelectorContext ctx)
    {
        var indices = Enumerable.Range(0, ctx.Allies.Count)
            .Where(i => !ctx.Allies[i].IsFainted)
            .ToArray();
        return new(Array.Empty<int>(), indices);
    }
}
