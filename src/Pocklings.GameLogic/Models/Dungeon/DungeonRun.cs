namespace Pocklings.GameLogic.Models;

public enum RunStatus
{
    Active,
    Won,   // player wiped the wave and is ready to advance
    Lost,  // player party wiped
    Abandoned
}

/// <summary>State of an in-progress dungeon run.</summary>
public sealed record DungeonRun
{
    public bool      IsActive    { get; init; }
    public RunStatus Status      { get; init; } = RunStatus.Active;
    public int       CurrentFloor { get; init; } = 1;
    public int       RngSeed     { get; init; }
    public int       RngCounter  { get; init; }   // ticks up each use to advance RNG deterministically

    public int GoldEarnedThisRun { get; init; }

    // Computed helpers

    /// <summary>True while the dungeon run is active (not lost, not abandoned).</summary>
    public bool IsInBattle => IsActive && Status == RunStatus.Active;
}

