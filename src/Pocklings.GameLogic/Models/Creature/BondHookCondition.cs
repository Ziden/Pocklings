namespace Pocklings.GameLogic.Models;

/// <summary>
/// The personality-based condition that must be satisfied for a wild creature
/// to be captured.  Evaluated automatically when an enemy at ≤25 % HP is defeated.
///
/// Each species has exactly one bond hook.  <see cref="None"/> means the creature
/// cannot be captured by any means.
/// </summary>
public enum BondHookCondition
{
    /// <summary>Species is not capturable.</summary>
    None = 0,

    /// <summary>Embrix — the enemy must be Burning when defeated.</summary>
    EnemyHasBurn = 1,

    /// <summary>Tidepaw — the killing blow must deal ≤1 damage (gentle approach).</summary>
    GentleKill = 2,

    /// <summary>Thicket — the enemy must be Corroded when defeated.</summary>
    EnemyHasCorroded = 3,

    /// <summary>Grubmite — the player party must have 3 or more alive members.</summary>
    LargeParty = 4,

    /// <summary>Pebblor — the player must already have a Pebblor of this species in the party.</summary>
    AlreadyHasSameSpecies = 5,

    /// <summary>Tetherclaw — the enemy must be adjacent (≤1 tile) to a player ally when defeated.</summary>
    EnemyNearAlly = 6,

    /// <summary>Voltick — the enemy must have been forcibly repositioned (knockback/pull) this round.</summary>
    EnemyWasKnockedBack = 7,

    /// <summary>Mouldrift — the enemy must have any status condition when defeated.</summary>
    EnemyHasAnyStatus = 8,

    /// <summary>Spitspore — the player leader must be above 50 % HP (stayed safe at range).</summary>
    LeaderHealthy = 9,

    /// <summary>Frostmaw — the enemy must be Frozen when defeated.</summary>
    EnemyHasFreeze = 10,

    /// <summary>Cindergate — the player leader must be at or below 50 % HP (proven in battle).</summary>
    LeaderBlooded = 11,

    /// <summary>Voidscrawl — the player must be fighting solo (exactly 1 alive party member).</summary>
    SoloPlayer = 12,
}
