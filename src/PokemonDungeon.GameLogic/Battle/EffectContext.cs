using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Mutable execution context passed to every <see cref="IEffectHandler"/>.
/// The engine creates one instance per individual effect and reads back
/// <see cref="Actor"/>, <see cref="Working"/>, and <see cref="DealtDamage"/>
/// after the handler returns.
/// </summary>
public sealed class EffectContext
{
    public required CreatureInstance       Actor          { get; set; }
    /// <summary>The actor's own team list (mutable). Index <see cref="ActorIndex"/> is the actor's slot.</summary>
    public required List<CreatureInstance> Allies         { get; set; }
    /// <summary>The actor's slot inside <see cref="Allies"/>.</summary>
    public required int                    ActorIndex     { get; set; }
    /// <summary>The opposing team list (mutable).</summary>
    public required List<CreatureInstance> Working        { get; set; }
    public required int                    TargetIndex    { get; set; }
    public required DeterministicRng       Rng            { get; set; }
    public required List<BattleLogEntry>   Log            { get; set; }
    public required ActionExplanation      Why            { get; set; }
    public required ITargetSelectorRegistry TargetSelectors { get; set; }
    /// <summary>Gambit id used for move-id tagging in log entries.</summary>
    public required string                 GambitId       { get; set; }
    /// <summary>Gambit display name used inside log messages.</summary>
    public required string                 GambitName     { get; set; }
    /// <summary>
    /// Set to <c>true</c> by any handler that successfully deals damage so that
    /// the engine knows the fallback basic-attack is not required this turn.
    /// </summary>
    public bool DealtDamage { get; set; }
    /// <summary>
    /// Positional snapshot for this combat round, shared with <see cref="TurnPhaseContext.CombatPositions"/>.
    /// Positional effect handlers mutate this dictionary to move combatants.
    /// Null when no floor data is available.
    /// </summary>
    public Dictionary<string, GridPos>? CombatPositions { get; set; }
    /// <summary>Builds a <see cref="TargetSelectorContext"/> from the current effect context.</summary>
    public TargetSelectorContext ToSelectorContext() => new()
    {
        Actor              = Actor,
        Allies             = Allies,
        ActorIndex         = ActorIndex,
        Opponents          = Working,
        DefaultTargetIndex = TargetIndex,
        Rng                = Rng,
    };
}
