using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Assembles a complete <see cref="GameDataSheet"/> from the seven embedded
/// JSON files stored under <c>Configs/DataBundle/</c>.
///
/// Each file owns exactly one logical slice of the sheet:
/// <list type="bullet">
///   <item><c>game_config.json</c>   — version, starter IDs, enemy tier pools, floor bands</item>
///   <item><c>species.json</c>       — all species definitions</item>
///   <item><c>gambits.json</c>       — all gambit definitions</item>
///   <item><c>shop_items.json</c>    — hub shop item definitions</item>
///   <item><c>presets.json</c>       — built-in rule sheet presets</item>
///   <item><c>floor_presets.json</c> — authored floor layouts</item>
/// </list>
///
/// Add new content by editing the relevant JSON file — no C# rebuild required
/// for data-only changes once the assembly is deployed.
/// </summary>
public static class DataBundleLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Loads and merges all DataBundle JSON files into one <see cref="GameDataSheet"/>.
    /// Throws <see cref="InvalidOperationException"/> if any file is missing or malformed.
    /// </summary>
    public static GameDataSheet Load()
    {
        var config       = Deserialize<GameConfigJson>   ("game_config.json");
        var species      = Deserialize<List<SpeciesDefinition>>("species.json");
        var gambits      = Deserialize<List<GambitDefinition>> ("gambits.json");
        var shopItems    = Deserialize<List<GameItem>>          ("shop_items.json");
        var presets      = Deserialize<List<RuleSheet>>        ("presets.json");
        var floorPresets = Deserialize<List<FloorPreset>>      ("floor_presets.json");
        var loreChunks   = Deserialize<List<LoreChunk>>        ("Lore/LoreChunks.json");
        var monsterLore  = Deserialize<List<MonsterLoreEntry>> ("Lore/MonsterLore.json");

        return new GameDataSheet
        {
            Version        = config.Version,
            StarterIds     = config.StarterIds,
            EnemyTierPools = config.EnemyTierPools,
            FloorBands     = config.FloorBands,
            Species        = species,
            Gambits        = gambits,
            ShopItems      = shopItems,
            Presets        = presets,
            FloorPresets   = floorPresets,
            LoreChunks     = loreChunks,
            MonsterLoreEntries = monsterLore,
        };
    }

    private static T Deserialize<T>(string fileName)
    {
        var assembly     = Assembly.GetExecutingAssembly();
        var normalized   = fileName.Replace('\\', '.').Replace('/', '.');
        var resourceName = $"Pocklings.GameLogic.Configs.DataBundle.{normalized}";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{resourceName}' not found. " +
                $"Ensure 'Configs/DataBundle/{fileName}' has Build Action = EmbeddedResource.");

        return JsonSerializer.Deserialize<T>(stream, Options)
            ?? throw new InvalidOperationException($"'{fileName}' deserialized to null.");
    }
}

/// <summary>Internal DTO that mirrors the shape of <c>game_config.json</c>.</summary>
internal sealed class GameConfigJson
{
    public string                    Version        { get; init; } = "1.0";
    public IReadOnlyList<string>     StarterIds     { get; init; } = Array.Empty<string>();
    public Dictionary<int, string[]> EnemyTierPools { get; init; } = new();
    public IReadOnlyList<FloorBand>  FloorBands     { get; init; } = Array.Empty<FloorBand>();
}
