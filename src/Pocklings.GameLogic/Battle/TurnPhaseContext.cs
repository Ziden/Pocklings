using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Shared mutable state threaded through every <see cref="ITurnPhaseHandler"/>
/// during a single combatant's turn.
///
/// Infrastructure fields are read-only after creation.
/// State fields (<see cref="Actor"/>, <see cref="TargetIndex"/>, etc.) are
/// mutated in-place by each phase handler so the next phase sees the latest values.
/// </summary>
public sealed class TurnPhaseContext
{
    // ── Infrastructure (set once, never mutated by handlers) ─────────────────

    public required DeterministicRng        Rng            { get; init; }
    public required List<BattleLogEntry>    Log            { get; init; }
    public required IGambitCatalog          GambitCatalog  { get; init; }
    public required IEffectHandlerRegistry      EffectHandlers      { get; init; }
    public required IConditionEvaluatorRegistry ConditionEvaluators { get; init; }
    public required ITargetSelectorRegistry     TargetSelectors     { get; init; }

    // ── Per-turn mutable actor/team state ─────────────────────────────────────

    /// <summary>The combatant whose turn is being processed.</summary>
    public required CreatureInstance        Actor          { get; set; }

    /// <summary>
    /// The team list (playerMembers or enemyMembers) that contains
    /// <see cref="Actor"/> at index <see cref="ActorIndex"/>.
    /// Phase handlers write <see cref="Actor"/> back here after making changes.
    /// </summary>
    public required List<CreatureInstance>  Allies         { get; init; }

    /// <summary>Slot index of <see cref="Actor"/> inside <see cref="Allies"/>.</summary>
    public required int                     ActorIndex     { get; init; }

    /// <summary>The opposing team list.</summary>
    public required List<CreatureInstance>  Opponents      { get; init; }

    /// <summary>
    /// Positional snapshot for this combat round, keyed by creature InstanceId.
    /// Populated from <see cref="DungeonFloorMap"/> when combat starts.
    /// Mutated in-place by positional effects (Knockback, Pull, MoveToward, MaintainDistance).
    /// Null when no floor data is available (e.g. hub battles).
    /// </summary>
    public Dictionary<string, GridPos>? CombatPositions { get; set; }

    // ── Target indices ─────────────────────────────────────────────────────────

    /// <summary>
    /// Best live target among <see cref="Opponents"/> for the current phase.
    /// Refreshed by the engine at the start of each phase that requires a live target.
    /// </summary>
    public int TargetIndex { get; set; }

    /// <summary>
    /// Index of the primary target that was attacked during the <c>OnAttack</c> phase.
    /// Set by <see cref="Phases.OnAttackPhaseHandler"/> and used by
    /// <see cref="Phases.OnAllyHitPhaseHandler"/> and <see cref="Phases.OnKillPhaseHandler"/>.
    /// </summary>
    public int LastAttackTargetIndex { get; set; } = -1;

    // ── Phase communication flags ─────────────────────────────────────────────

    /// <summary>
    /// Set to <c>true</c> by the attack phase when at least one damage effect landed.
    /// Read by <see cref="Phases.OnAllyHitPhaseHandler"/> to gate reactive gambits
    /// and by <see cref="Phases.OnKillPhaseHandler"/> to avoid running unnecessarily.
    /// </summary>
    public bool DealtDamage { get; set; }

    /// <summary>
    /// When set to <c>true</c> by any phase handler, the engine skips all
    /// subsequent phases for this combatant's turn.
    /// </summary>
    public bool Stop { get; set; }
}
