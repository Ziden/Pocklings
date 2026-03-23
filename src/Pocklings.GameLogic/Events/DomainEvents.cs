using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Events;

// ── Dungeon lifecycle ─────────────────────────────────────────────────────────

/// <summary>A new dungeon run was started.</summary>
public record DungeonRunStarted(int Seed) : IDomainEvent;

/// <summary>The current wave was cleared and the player advanced to a new floor.</summary>
public record FloorAdvanced(int NewFloor) : IDomainEvent;

/// <summary>The current wave was cleared (status → Won, before AdvanceFloor is called).</summary>
public record WaveCleared(int Floor) : IDomainEvent;

/// <summary>All player Pockling fainted — the run is over.</summary>
public record DungeonRunLost : IDomainEvent;

/// <summary>The player voluntarily ended a run in progress.</summary>
public record DungeonRunAbandoned : IDomainEvent;

// ── Pockling ───────────────────────────────────────────────────────────────────

/// <summary>A player Pockling's HP reached zero during this battle tick.</summary>
public record PocklingFainted(string Nickname, string InstanceId) : IDomainEvent;

// ── Battle / floor tick ──────────────────────────────────────────────────────

/// <summary>
/// Fired by <see cref="Commands.MoveOnFloor"/> after a floor tick that actually
/// advanced the board state, either through movement or through combat.
/// <para><see cref="Frames"/> groups entries by action: each <see cref="RoundFrame"/>
/// contains entries that should be animated concurrently via <c>Task.WhenAll</c>;
/// frames themselves play sequentially.</para>
/// The flat log is available via <c>Frames.SelectMany(f =&gt; f.Entries)</c>.
/// </summary>
public record FloorTickCompleted(
    IReadOnlyList<RoundFrame> Frames
) : IDomainEvent;

// ── Mystery Dungeon floor movement ───────────────────────────────────────────

/// <summary>A floor tile map was generated and the player entered it.</summary>
public record FloorStarted(int Floor) : IDomainEvent;

/// <summary>The player leader moved one tile on the floor.</summary>
/// <param name="PlayerId">AccountId of the player who moved. \"player\" in single-player runs.</param>
public record PlayerMoved(string PlayerId, GridPos From, GridPos To) : IDomainEvent;

/// <summary>An enemy was defeated and removed from the floor map.</summary>
public record EnemyDefeatedOnFloor(string EnemyInstanceId) : IDomainEvent;

/// <summary>The player reached the stairs tile — ready to descend.</summary>
public record StairsReached(int Floor) : IDomainEvent;

// ── Floor items ───────────────────────────────────────────────────────────────

/// <summary>Player stepped on a gold cache or mystery chest (gold variant).</summary>
public record GoldCachePickedUp(int Amount) : IDomainEvent;

/// <summary>Player stepped on a healing herb; the most injured party member was healed.</summary>
public record HealingHerbPickedUp(string TargetNickname, int HealAmount) : IDomainEvent;

/// <summary>An enemy was captured: its bond-hook condition was met when it was defeated at low HP.</summary>
public record CaptureSucceeded(string SpeciesId, string Nickname) : IDomainEvent;
