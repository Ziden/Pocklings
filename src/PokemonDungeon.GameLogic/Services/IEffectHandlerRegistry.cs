using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Looks up the <see cref="IEffectHandler"/> registered for a given
/// <see cref="GambitEffectType"/>. Inject into <see cref="BattleEngine"/>
/// to add new effect types without opening the engine.
/// </summary>
public interface IEffectHandlerRegistry
{
    /// <summary>Returns <c>true</c> when a handler is registered for <paramref name="type"/>.</summary>
    bool CanHandle(GambitEffectType type);

    /// <summary>
    /// Returns the handler for <paramref name="type"/>.
    /// Throws <see cref="KeyNotFoundException"/> when no handler is registered.
    /// </summary>
    IEffectHandler Get(GambitEffectType type);
}
