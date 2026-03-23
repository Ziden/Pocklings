namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Entry point for the built-in game content.
/// Delegates entirely to <see cref="DataBundleLoader"/>, which reads each
/// content slice from its own embedded JSON file under <c>Configs/DataBundle/</c>.
/// </summary>
public static class BuiltInGameData
{
    /// <summary>The complete built-in game data sheet, loaded once at first access.</summary>
    public static readonly GameDataSheet Sheet = DataBundleLoader.Load();
}
