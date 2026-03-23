using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// A complete, self-contained snapshot of all static game content.
/// All fields map directly to what System.Text.Json can round-trip without
/// any custom converters beyond JsonStringEnumConverter — intentionally so.
///
/// Today it is populated by <see cref="BuiltInGameData.Sheet"/>.
/// To migrate to JSON files: deserialize into this type and call
///     GameConfigRuntime.Apply(sheet);
/// </summary>
public sealed record GameDataSheet
{
    /// <summary>Optional config version tag used for logging/telemetry.</summary>
    public string Version { get; init; } = "built-in";

    /// <summary>All species definitions.  Key lookup is built by the catalog on Load().</summary>
    public IReadOnlyList<SpeciesDefinition> Species    { get; init; } = Array.Empty<SpeciesDefinition>();

    /// <summary>Ordered species ids available to the player as starting creatures.</summary>
    public IReadOnlyList<string>            StarterIds { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Maps floor tier (0-3+) to the enemy species id pool for that tier.
    ///   0 = floors  1-10  (novice)
    ///   1 = floors 11-20  (intermediate)
    ///   2 = floors 21-30  (advanced)
    ///   3 = floors 31+    (elite)
    /// JSON serializes int keys as string keys ("0","1",...) which System.Text.Json handles automatically.
    /// </summary>
    public Dictionary<int, string[]> EnemyTierPools { get; init; } = new();

    /// <summary>
    /// Optional per-floor-range modifiers applied to dungeon enemies.
    /// Bands are evaluated first-match; floors not covered by any band get 100 % for both values.
    /// DamagePct and HpPct are integer percentages (100 = unmodified).
    /// </summary>
    public IReadOnlyList<FloorBand> FloorBands { get; init; } = Array.Empty<FloorBand>();

    /// <summary>All gambit definitions used by the battle engine.</summary>
    public IReadOnlyList<GambitDefinition> Gambits { get; init; } = Array.Empty<GambitDefinition>();

    /// <summary>All shop item definitions available to the hub shop.</summary>
    public IReadOnlyList<GameItem> ShopItems { get; init; } = Array.Empty<GameItem>();

    /// <summary>
    /// Built-in rule sheet presets made available to players.
    /// Loaded into <see cref="Services.IRuleSheetCatalog"/> at startup.
    /// </summary>
    public IReadOnlyList<RuleSheet> Presets { get; init; } = Array.Empty<RuleSheet>();

    /// <summary>
    /// Authored floor layouts.  When a preset exists for a floor number the
    /// procedural generator is bypassed.  Loaded into
    /// <see cref="Services.IFloorPresetCatalog"/> at startup.
    /// </summary>
    public IReadOnlyList<FloorPreset> FloorPresets { get; init; } = Array.Empty<FloorPreset>();

    /// <summary>
    /// Lore entries shown in the in-game Book page.
    /// Loaded into <see cref="Services.ILoreChunkConfigs"/> at startup.
    /// </summary>
    public IReadOnlyList<LoreChunk> LoreChunks { get; init; } = Array.Empty<LoreChunk>();

    /// <summary>
    /// Per-species lore used by the Species Catalog screen.
    /// Loaded into <see cref="Services.IMonsterLoreConfigs"/> at startup.
    /// </summary>
    public IReadOnlyList<MonsterLoreEntry> MonsterLoreEntries { get; init; } = Array.Empty<MonsterLoreEntry>();
}
