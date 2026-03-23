namespace Pocklings.GameLogic.Models;

/// <summary>
/// Single source of truth for constructing <see cref="GameItem"/> instances in code.
///
/// Floor-drop archetypes are exposed as <c>static readonly</c> fields so they
/// are allocated once and shared freely.
///
/// Shop items are data-driven and created by JSON deserialization — no factory
/// method is needed for them.
/// </summary>
public static class ItemFactory
{
    // ── Floor-drop archetypes ─────────────────────────────────────────────────

    /// <summary>
    /// Gold cache for the given <paramref name="floor"/>.
    /// The exact gold amount is pre-computed here so that
    /// <see cref="Commands.MoveOnFloor"/> can apply it without any floor-specific formula.
    /// </summary>
    public static GameItem GoldCache(int floor) => new(
        "GoldCache",
        "Gold Cache",
        "Grants gold",
        new GoldMeta(15 + floor * 5));

    /// <summary>Healing herb: restores MaxHp÷5 to the most-injured party member.</summary>
    public static readonly GameItem HealingHerb = new(
        "HealingHerb",
        "Healing Herb",
        "Heals most injured member",
        new HealMeta(HealTarget.BestTarget));

    /// <summary>Mystery chest: content (gold or herb) resolved by tile-coordinate parity at pickup.</summary>
    public static readonly GameItem MysteryChest = new(
        "MysteryChest",
        "Mystery Chest",
        "Unknown contents",
        new MysteryMeta());

    // ── Preset-id parser ──────────────────────────────────────────────────────

    /// <summary>
    /// The set of valid <c>ItemType</c> strings accepted by
    /// <see cref="FromPresetId"/> and validated by
    /// <c>GameConfigValidator</c> at startup.
    /// </summary>
    public static readonly IReadOnlySet<string> ValidPresetIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HealingHerb", "GoldCache", "MysteryChest",
        };

    /// <summary>
    /// Returns the <see cref="GameItem"/> that corresponds to the
    /// <c>ItemType</c> string used in <c>floor_presets.json</c>.
    /// <c>null</c> or empty strings default to <see cref="HealingHerb"/>.
    /// Throws <see cref="InvalidOperationException"/> on unrecognised values so
    /// authoring typos are caught at level-load time.
    /// </summary>
    /// <param name="itemType">The <c>ItemType</c> string from the preset JSON.</param>
    /// <param name="floor">The floor number; used to pre-compute gold amounts.</param>
    public static GameItem FromPresetId(string? itemType, int floor)
    {
        if (string.IsNullOrEmpty(itemType))
            return HealingHerb;

        return itemType.ToLowerInvariant() switch
        {
            "healingherb"      => HealingHerb,
            "goldcache"        => GoldCache(floor),
            "mysterychest"     => MysteryChest,
            _ => throw new InvalidOperationException(
                $"Unknown ItemType '{itemType}' in floor preset. " +
                $"Valid values: {string.Join(", ", ValidPresetIds)}"),
        };
    }
}
