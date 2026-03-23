using Pocklings.GameLogic.Battle;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Ordered list of <see cref="ITurnPhaseHandler"/> instances that define
/// the per-combatant turn sequence in the battle loop.
///
/// Insert, remove, or replace entries to extend the combat loop without
/// opening <see cref="BattleEngine"/>.
/// </summary>
public interface ITurnPhaseRegistry
{
    /// <summary>Phases executed in order for each combatant's turn.</summary>
    IReadOnlyList<ITurnPhaseHandler> Phases { get; }
}
