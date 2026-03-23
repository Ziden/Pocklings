namespace Pocklings.GameLogic.Models;

/// <summary>
/// Immutable species definition.
/// Damage output is entirely defined by the creature's gambits (<see cref="GambitDefinition"/>);
/// species only owns HP. Floor-band modifiers scale per-enemy damage further.
/// </summary>
public sealed record SpeciesDefinition(
    string Id,
    string Name,
    int BaseHp
)
{
    /// <summary>
    /// One-line role label shown in Quick Prep enemy/party cards.
    /// Examples: "Speed Striker", "Sturdy Defender", "Status Spreader".
    /// </summary>
    public string RoleTag { get; init; } = "Fighter";

    /// <summary>
    /// Hex colour string used for the 3-D token in the battle arena.
    /// Format: "#RRGGBB" (no alpha).  Empty string = client falls back to a default colour.
    /// Intentionally a plain string so this model has no engine dependency.
    /// </summary>
    public string ColorHex { get; init; } = "";

    /// <summary>
    /// Bond-hook capture condition for this species.
    /// Met automatically when the enemy is at ≤25 % HP and defeated while the condition holds.
    /// </summary>
    public BondHookCondition BondHook { get; init; } = BondHookCondition.None;

    /// <summary>
    /// Gambits that every instance of this species starts with.
    /// </summary>
    public IReadOnlyList<string> DefaultGambitIds { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Maximum energy pool for this species.  Every gambit costs energy;
    /// creatures regen 1 energy per floor step.
    /// </summary>
    public int BaseEnergy { get; init; } = 10;
}
