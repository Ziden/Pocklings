using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Effects;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle.Registries;

/// <summary>
/// Dictionary-backed <see cref="IEffectHandlerRegistry"/>.
/// Constructed with whatever set of <see cref="IEffectHandler"/> instances the
/// caller supplies — the production default lives in <see cref="BuiltInEffectHandlers"/>.
/// </summary>
public sealed class EffectHandlerRegistry : IEffectHandlerRegistry
{
    private readonly Dictionary<GambitEffectType, IEffectHandler> _handlers;

    public EffectHandlerRegistry(IEnumerable<IEffectHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.EffectType);
    }

    public bool CanHandle(GambitEffectType type) => _handlers.ContainsKey(type);

    public IEffectHandler Get(GambitEffectType type)
    {
        if (_handlers.TryGetValue(type, out var h)) return h;
        throw new KeyNotFoundException(
            $"No IEffectHandler registered for GambitEffectType.{type}. " +
            "Implement IEffectHandler and add it to the registry.");
    }
}

/// <summary>Default set of handlers for every built-in effect type.</summary>
public static class BuiltInEffectHandlers
{
    public static IReadOnlyList<IEffectHandler> All { get; } =
    [
        new HealFlatHandler(),
        new HealPercentHandler(),
        new ApplyStatusHandler(),
        new DamageFlatHandler(),
        new KnockbackHandler(),
        new PullHandler(),
        new MoveTowardHandler(),
        new MaintainDistanceHandler(),
    ];

    public static EffectHandlerRegistry CreateRegistry() => new(All);
}
