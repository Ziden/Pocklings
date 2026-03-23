namespace Pocklings.GameLogic.Models;

[Flags]
public enum BattleHitFlags
{
    None            = 0,
    Critical        = 1 << 0,
    Missed          = 1 << 1,
    Blocked         = 1 << 2,
    KilledTarget    = 1 << 3,
    StatusApplied   = 1 << 4,
    StatusResisted  = 1 << 5,
    DamageOverTime  = 1 << 6,
    Recoil          = 1 << 7,
    Drain           = 1 << 8,
    Heal            = 1 << 9,
    MultiHit        = 1 << 10,
}

public enum BattleEventType
{
    Attack,
    StatusApplied,
    StatusDamage,
    Fainted,
    Missed,
    NoEffect,
    CantMove,       // paralysis/sleep/freeze
    WaveCleared,
    RunLost,
    /// <summary>A combatant changed position due to Knockback, Pull, MoveToward, or MaintainDistance.</summary>
    Move
}

/// <summary>Single event in a battle round log.</summary>
public sealed record BattleLogEntry(
    BattleEventType EventType,
    string ActorId,
    string? TargetId,
    string? MoveId,
    int Damage,
    string Description,
    BattleHitFlags HitFlags = BattleHitFlags.None
)
{
    /// <summary>
    /// Why this action happened. Populated for gambit-driven entries.
    /// </summary>
    public ActionExplanation? Why { get; init; }

    /// <summary>
    /// Destination grid coordinate for <see cref="BattleEventType.Move"/> entries.
    /// Null for non-movement events.
    /// </summary>
    public GridPos? MoveTo { get; init; }

    /// <summary>
    /// HP of the damaged creature after this entry resolves.
    /// Set for <see cref="BattleEventType.Attack"/> (target's HP after the hit) and
    /// <see cref="BattleEventType.StatusDamage"/> (actor's HP after the tick).
    /// Zero for all other event types.
    /// </summary>
    public int ResultingHp { get; init; }
}
