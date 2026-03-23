using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Selectors;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle.Registries;

/// <summary>
/// Dictionary-backed <see cref="ITargetSelectorRegistry"/>.
/// </summary>
public sealed class TargetSelectorRegistry : ITargetSelectorRegistry
{
    private readonly Dictionary<GambitEffectTarget, ITargetSelector> _selectors;

    public TargetSelectorRegistry(IEnumerable<ITargetSelector> selectors)
    {
        _selectors = selectors.ToDictionary(s => s.Target);
    }

    public bool CanResolve(GambitEffectTarget target) => _selectors.ContainsKey(target);

    public TargetResolution Resolve(GambitEffectTarget target, TargetSelectorContext ctx)
    {
        if (_selectors.TryGetValue(target, out var s))
            return s.Resolve(ctx);
        return TargetResolution.Empty;
    }
}

/// <summary>Factory for the built-in set of target selectors.</summary>
public static class BuiltInTargetSelectors
{
    public static IReadOnlyList<ITargetSelector> All { get; } =
    [
        new SelfSelector(),
        new SingleTargetSelector(),
        new AllOpponentsSelector(),
        new AllAlliesSelector(),
        new LowestHpAllySelector(),
        new RandomEnemySelector(),
        new HighestHpEnemySelector(),
    ];

    public static ITargetSelectorRegistry CreateRegistry()
        => new TargetSelectorRegistry(All);
}
