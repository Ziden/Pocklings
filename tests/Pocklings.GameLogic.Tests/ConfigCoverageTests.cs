using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

public class ConfigCoverageTests
{
    [Fact]
    public void GameConfigValidator_ValidateOrThrow_AllowsBuiltInSheet()
    {
        GameConfigValidator.ValidateOrThrow(BuiltInGameData.Sheet);
    }

    [Fact]
    public void GameConfigValidator_ValidateOrThrow_ThrowsWithVersionAndErrors()
    {
        var invalid = new GameDataSheet
        {
            Version = "invalid-sheet",
            Species = Array.Empty<SpeciesDefinition>(),
            StarterIds = new[] { "missing_species" },
            EnemyTierPools = new Dictionary<int, string[]>
            {
                [0] = Array.Empty<string>(),
            },
            Gambits = Array.Empty<GambitDefinition>(),
            ShopItems = Array.Empty<GameItem>(),
            FloorPresets = Array.Empty<FloorPreset>(),
        };

        var ex = Assert.Throws<InvalidOperationException>(() => GameConfigValidator.ValidateOrThrow(invalid));
        Assert.Contains("invalid-sheet", ex.Message);
        Assert.Contains("Species list is empty.", ex.Message);
        Assert.Contains("Gambit list is empty.", ex.Message);
        Assert.Contains("Shop item list is empty.", ex.Message);
    }

    [Fact]
    public void GameConfigValidator_Validate_CollectsDuplicateAndReferenceErrors()
    {
        var speciesA = new SpeciesDefinition("s1", "Species One", 10)
        {
            DefaultGambitIds = new[] { "missing_gambit" },
        };
        var speciesB = new SpeciesDefinition("s1", "Species One Duplicate", 11)
        {
            DefaultGambitIds = new[] { "missing_gambit" },
        };

        var gambit = MakeGambit("dup_gambit");

        var shopItem = new GameItem(
            "shop_1",
            "Shop Item",
            "Desc",
            new HealMeta(HealTarget.BestTarget),
            10);
        var duplicateShopItem = shopItem with { Cost = -1 };

        var invalidPreset = new FloorPreset
        {
            Floor = 7,
            Rooms = new FloorPresetRoom[]
            {
                new() { Content = FloorRoomContent.Encounter, SpeciesId = " " },
                new() { Content = FloorRoomContent.Encounter, SpeciesId = "unknown_species" },
                new() { Content = FloorRoomContent.Item, ItemType = "InvalidItemType" },
            },
        };

        var duplicateFloorPreset = new FloorPreset
        {
            Floor = 7,
            Rooms = new FloorPresetRoom[]
            {
                new() { Content = FloorRoomContent.PlayerSpawn },
                new() { Content = FloorRoomContent.Stairs },
            },
        };

        var sheet = new GameDataSheet
        {
            Version = "broken-sheet",
            Species = new[] { speciesA, speciesB },
            StarterIds = new[] { "starter_missing" },
            EnemyTierPools = new Dictionary<int, string[]>
            {
                [0] = Array.Empty<string>(),
                [1] = new[] { "unknown_species" },
            },
            Gambits = new[] { gambit, gambit },
            ShopItems = new[] { shopItem, duplicateShopItem },
            FloorPresets = new[] { invalidPreset, duplicateFloorPreset },
        };

        var errors = GameConfigValidator.Validate(sheet);

        Assert.Contains("Duplicate species ids: s1", errors);
        Assert.Contains("Starter species id 'starter_missing' does not exist.", errors);
        Assert.Contains("Enemy tier pool 0 is empty.", errors);
        Assert.Contains("Enemy tier pool 1 references unknown species 'unknown_species'.", errors);
        Assert.Contains("Duplicate gambit ids: dup_gambit", errors);
        Assert.Contains("Gambit list must include fallback id 'none'.", errors);
        Assert.Contains("Species 's1' references unknown default gambit 'missing_gambit'.", errors);
        Assert.Contains("Duplicate shop item ids: shop_1", errors);
        Assert.Contains("Shop item 'shop_1' has negative cost -1.", errors);
        Assert.Contains("Duplicate floor preset entries for floor(s): 7", errors);
        Assert.Contains("Floor 7 preset: Encounter room has no SpeciesId.", errors);
        Assert.Contains("Floor 7 preset: Encounter room references unknown species 'unknown_species'.", errors);
        Assert.Contains(errors, e => e.StartsWith(
            "Floor 7 preset: Item room has unknown ItemType 'InvalidItemType'.",
            StringComparison.Ordinal));
        Assert.Contains("Floor 7 preset: missing PlayerSpawn room.", errors);
        Assert.Contains("Floor 7 preset: missing Stairs room.", errors);
    }

    [Fact]
    public void GameConfigRuntime_Apply_RefreshesDefaultAndRuntimeConfigs()
    {
        var originalDefault = PocklingGameConfigs.Default;
        var originalRuntimeConfigs = PocklingGameRuntime.Default.Configs;

        try
        {
            var runtimeOnlyItem = new GameItem(
                "runtime_test_item",
                "Runtime Test Item",
                "Added by test",
                new HealMeta(HealTarget.BestTarget),
                1);

            var sheet = BuiltInGameData.Sheet with
            {
                ShopItems = BuiltInGameData.Sheet.ShopItems
                    .Concat(new[] { runtimeOnlyItem })
                    .ToArray(),
            };

            GameConfigRuntime.Apply(sheet);

            Assert.NotSame(originalDefault, PocklingGameConfigs.Default);
            Assert.Same(PocklingGameConfigs.Default, PocklingGameRuntime.Default.Configs);

            var shop = PocklingGameConfigs.Default.Get<IShopCatalog>();
            Assert.Equal("runtime_test_item", shop.Get("runtime_test_item").Id);
        }
        finally
        {
            PocklingGameConfigs.ReplaceDefault(originalDefault);
            PocklingGameRuntime.Default.ReplaceConfigs(originalRuntimeConfigs);
        }
    }

    [Fact]
    public void ShopCatalog_Get_ThrowsForUnknownId()
    {
        var item = new GameItem(
            "known",
            "Known",
            "Known item",
            new HealMeta(HealTarget.BestTarget),
            5);
        var catalog = new ShopCatalog(new[] { item });

        Assert.Single(catalog.All);
        Assert.Equal(item, catalog.Get("known"));
        Assert.Throws<KeyNotFoundException>(() => catalog.Get("missing"));
    }

    [Fact]
    public void LoreChunkConfigs_Default_IsLoadedAndAccessible()
    {
        Assert.NotEmpty(BuiltInGameData.Sheet.LoreChunks);

        var lore = PocklingGameConfigs.Default.Get<ILoreChunkConfigs>();
        Assert.NotEmpty(lore.All);
        Assert.All(lore.All, chunk =>
        {
            Assert.False(string.IsNullOrWhiteSpace(chunk.Title));
            Assert.False(string.IsNullOrWhiteSpace(chunk.Text));
        });
    }

    [Fact]
    public void RuleSheetCatalog_GetAll_ReturnsExpectedSheets()
    {
        var first = new RuleSheet("a", "A", Array.Empty<RuleSlot>());
        var second = new RuleSheet("b", "B", Array.Empty<RuleSlot>());
        var catalog = new RuleSheetCatalog(new[] { first, second });

        Assert.Null(catalog.Get("missing"));

        var all = catalog.GetAll();
        Assert.Equal(2, all.Count);
        Assert.Contains(first, all);
        Assert.Contains(second, all);
    }

    [Fact]
    public void PocklingGameConfigs_Get_ThrowsForUnregisteredType()
    {
        var defaults = PocklingGameConfigs.Default;
        var configs = new PocklingGameConfigs(
            defaults.Get<ISpeciesCatalog>(),
            defaults.Get<IShopCatalog>(),
            defaults.Get<IGambitCatalog>(),
            defaults.Get<IRuleSheetCatalog>(),
            defaults.Get<IFloorPresetCatalog>(),
            defaults.Get<ILoreChunkConfigs>(),
            defaults.Get<IMonsterLoreConfigs>());

        var ex = Assert.Throws<InvalidOperationException>(() => configs.Get<IGameLogic>());
        Assert.Contains("IGameLogic", ex.Message);
    }

    private static GambitDefinition MakeGambit(string id)
        => new(
            id,
            $"{id}_name",
            $"{id}_desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),
            Array.Empty<GambitEffect>());
}
