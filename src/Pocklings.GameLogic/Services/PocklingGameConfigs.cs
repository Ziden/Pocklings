using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Configs;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Default <see cref="IGameConfigs"/> for this game.
/// Holds compiled config objects in a simple type-to-instance dictionary.
/// </summary>
public sealed class PocklingGameConfigs : IGameConfigs
{
    public static PocklingGameConfigs Default { get; private set; } = FromSheet(BuiltInGameData.Sheet);

    private readonly Dictionary<Type, object> _configs;

    public PocklingGameConfigs(
        ISpeciesCatalog speciesCatalog,
        IShopCatalog shopCatalog,
        IGambitCatalog gambitCatalog,
        IRuleSheetCatalog ruleSheetCatalog,
        IFloorPresetCatalog floorPresetCatalog,
        ILoreChunkConfigs loreChunkConfigs,
        IMonsterLoreConfigs monsterLoreConfigs)
    {
        _configs = new()
        {
            [typeof(ISpeciesCatalog)]  = speciesCatalog,
            [typeof(IShopCatalog)]     = shopCatalog,
            [typeof(IGambitCatalog)]   = gambitCatalog,
            [typeof(IRuleSheetCatalog)] = ruleSheetCatalog,
            [typeof(IFloorPresetCatalog)] = floorPresetCatalog,
            [typeof(ILoreChunkConfigs)] = loreChunkConfigs,
            [typeof(IMonsterLoreConfigs)] = monsterLoreConfigs,
        };
    }

    public static PocklingGameConfigs FromSheet(GameDataSheet sheet)
        => new(
            speciesCatalog: new SpeciesCatalog(sheet),
            shopCatalog: new ShopCatalog(sheet.ShopItems),
            gambitCatalog: new GambitCatalog(sheet.Gambits),
            ruleSheetCatalog: new RuleSheetCatalog(sheet.Presets),
            floorPresetCatalog: new FloorPresetCatalog(sheet.FloorPresets),
            loreChunkConfigs: new LoreChunkConfigs(sheet.LoreChunks),
            monsterLoreConfigs: new MonsterLoreConfigs(sheet.MonsterLoreEntries));

    public static void ReplaceDefault(PocklingGameConfigs configs)
    {
        Default = configs;
    }

    public T Get<T>() where T : class
    {
        if (_configs.TryGetValue(typeof(T), out var c)) return (T)c;

        throw new InvalidOperationException(
            $"Config object '{typeof(T).Name}' not registered in PocklingGameConfigs.");
    }
}
