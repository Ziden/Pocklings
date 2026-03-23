using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Handles one phase of a single combatant's turn in the battle loop.
///
/// <para>
/// To add a new trigger event (e.g. <c>OnStatusReceived</c>, <c>OnAllyDeath</c>):
/// <list type="number">
///   <item>Add the value to <see cref="GambitEvent"/>.</item>
///   <item>Implement this interface.</item>
///   <item>Register the handler at the desired position in an
///         <see cref="Services.ITurnPhaseRegistry"/>.</item>
/// </list>
/// <see cref="BattleEngine"/> never needs to be opened.
/// </para>
/// </summary>
public interface ITurnPhaseHandler
{
    /// <summary>The gambit event this handler drives.</summary>
    GambitEvent Phase { get; }

    /// <summary>
    /// When <c>true</c> the engine skips this phase and breaks the phase loop
    /// as soon as <see cref="BattleEngine.SelectTargetIndex"/> returns −1
    /// (all opponents fainted). Set to <c>false</c> for reactive phases that
    /// must still run after the primary target dies (e.g. OnKill, OnAllyHit).
    /// </summary>
    bool RequiresLiveTarget { get; }

    /// <summary>
    /// Execute the phase, mutating <paramref name="ctx"/> in-place.
    /// The engine syncs <see cref="TurnPhaseContext.Actor"/> back to
    /// <see cref="TurnPhaseContext.Allies"/> after each call.
    /// </summary>
    void Execute(TurnPhaseContext ctx);
}
