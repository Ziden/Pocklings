using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Selectors;

/// <summary>
/// Self — targets the acting creature (ally index = actor's own slot).
/// </summary>
public sealed class SelfSelector : ITargetSelector
{
    public GambitEffectTarget Target => GambitEffectTarget.Self;

    public TargetResolution Resolve(TargetSelectorContext ctx)
        => new(Array.Empty<int>(), new[] { ctx.ActorIndex });
}
