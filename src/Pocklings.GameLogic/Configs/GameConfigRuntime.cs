using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Applies a config sheet by rebuilding compiled catalogs and swapping
/// the default runtime catalogs.
/// </summary>
public static class GameConfigRuntime
{
    public static void Apply(GameDataSheet sheet)
    {
        var configs = PocklingGameConfigs.FromSheet(sheet);
        PocklingGameConfigs.ReplaceDefault(configs);
        PocklingGameRuntime.Default.ReplaceConfigs(configs);
    }
}
