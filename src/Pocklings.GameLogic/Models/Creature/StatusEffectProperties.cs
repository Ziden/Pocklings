namespace Pocklings.GameLogic.Models;

/// <summary>
/// Single authoritative source for per-status-effect behaviour rules.
///
/// BattleEngine queries ONLY this class instead of having hardcoded switches.
/// Adding a new status effect requires only:
///   1. Adding an enum value in StatusEffect.cs
///   2. Adding entries in the relevant methods here.
/// </summary>
public static class StatusEffectProperties
{
    // ── Action blocking (start-of-turn) ──────────────────────────────────────

    /// <summary>
    /// True if the creature is always prevented from acting while this status
    /// is active (Sleep, Freeze). Decrements StatusTurnsLeft each blocked turn.
    /// </summary>
    public static bool AlwaysBlocks(StatusEffect s)
        => s is StatusEffect.Sleep or StatusEffect.Freeze;

    /// <summary>
    /// Probability (0-100) of being unable to act by chance.
    /// Only checked when <see cref="AlwaysBlocks"/> returns false.
    ///   Paralysis  – 25 % (classic)
    ///   Terrified  – 50 % (high-fear paralysis variant)
    ///   Confusion  – 33 % (scrambled thoughts)
    /// </summary>
    public static int ImmobiliseChance(StatusEffect s) => s switch
    {
        StatusEffect.Paralysis  => 25,
        StatusEffect.Terrified  => 50,
        StatusEffect.Confusion  => 33,
        _                       => 0
    };

    /// <summary>True if this status has a limited turn counter.</summary>
    public static bool HasTurnCounter(StatusEffect s)
        => s is StatusEffect.Sleep or StatusEffect.Freeze;

    // ── End-of-round damage ───────────────────────────────────────────────────

    /// <summary>
    /// Denominator N for end-of-round HP damage: damage = MaxHp / N.
    /// Returns 0 when the status deals no damage.
    ///   Burn / Poison – 1/8 MaxHp
    ///   Corroded      – 1/6 MaxHp (worse than poison; Tar/Fungus type moves)
    /// </summary>
    public static int EndOfRoundDamageN(StatusEffect s) => s switch
    {
        StatusEffect.Burn     => 8,
        StatusEffect.Poison   => 8,
        StatusEffect.Corroded => 6,
        _                     => 0
    };

    // ── Stat modifiers ────────────────────────────────────────────────────────

    /// <summary>
    /// Multiplier applied to the creature's effective physical Attack when
    /// calculating damage. Burn halves physical attack (original mechanic kept).
    /// Returns a value in (0, 1] — 1.0 = no modification.
    /// </summary>
    public static Core.FixedPoint PhysicalAttackMultiplier(StatusEffect s)
        => s == StatusEffect.Burn ? Core.FixedPoint.FromInt(1) / Core.FixedPoint.FromInt(2) : Core.FixedPoint.FromInt(1);

    /// <summary>
    /// Speed multiplier used when building the turn order.
    /// Paralysis halves speed; other statuses leave it unchanged.
    /// </summary>
    public static Core.FixedPoint SpeedMultiplier(StatusEffect s)
        => s == StatusEffect.Paralysis ? Core.FixedPoint.FromInt(1) / Core.FixedPoint.FromInt(2) : Core.FixedPoint.FromInt(1);

    // ── Flavour text ─────────────────────────────────────────────────────────

    /// <summary>In-battle message when a creature cannot act due to status.</summary>
    public static string BlockedMessage(string nickname, StatusEffect s) => s switch
    {
        StatusEffect.Sleep     => $"{nickname} is fast asleep!",
        StatusEffect.Freeze    => $"{nickname} is frozen solid!",
        StatusEffect.Paralysis => $"{nickname} is paralyzed and can't move!",
        StatusEffect.Terrified => $"{nickname} is too terrified to act!",
        StatusEffect.Confusion => $"{nickname} is too confused to move!",
        _                      => $"{nickname} can't move! ({s})"
    };

    /// <summary>In-battle message shown at end of round when status deals damage.</summary>
    public static string DamageMessage(string nickname, StatusEffect s, int dmg) => s switch
    {
        StatusEffect.Burn     => $"{nickname} is hurt by its burn! ({dmg} dmg)",
        StatusEffect.Poison   => $"{nickname} is hurt by poison! ({dmg} dmg)",
        StatusEffect.Corroded => $"{nickname} is corroding away! ({dmg} dmg)",
        _                     => $"{nickname} is hurt by {s}! ({dmg} dmg)"
    };

    /// <summary>Message shown when a status is applied to a target.</summary>
    public static string AppliedMessage(string nickname, StatusEffect s) => s switch
    {
        StatusEffect.Burn      => $"{nickname} was burned!",
        StatusEffect.Poison    => $"{nickname} was poisoned!",
        StatusEffect.Paralysis => $"{nickname} was paralyzed!",
        StatusEffect.Sleep     => $"{nickname} fell asleep!",
        StatusEffect.Freeze    => $"{nickname} was frozen!",
        StatusEffect.Confusion => $"{nickname} became confused!",
        StatusEffect.Corroded  => $"{nickname} is corroding!",
        StatusEffect.Terrified => $"{nickname} is terrified!",
        _                      => $"{nickname} now has {s}!"
    };
}
