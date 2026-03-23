using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Handles execution of one <see cref="GambitEffectType"/>.
/// <para>
/// To add a new effect primitive: implement this interface, register it.
/// <see cref="BattleEngine"/> never needs to be opened.
/// </para>
/// </summary>
public interface IEffectHandler
{
    /// <summary>The effect type this handler serves.</summary>
    GambitEffectType EffectType { get; }

    /// <summary>
    /// Mutates <paramref name="ctx"/> in-place — no return value required.
    /// Guards (e.g. wrong target type, already at max HP) should simply return
    /// early without modifying the context.
    /// </summary>
    void Execute(GambitEffect effect, EffectContext ctx);
}
