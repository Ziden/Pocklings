using Pocklings.GameLogic.Configs;

namespace Pocklings.Backend.Services;

/// <summary>
/// Runs once at startup and applies the built-in game config sheet.
/// This does not fetch remote catalogs.
/// </summary>
public sealed class GameConfigStartupLoader : IHostedService
{
    private readonly ILogger<GameConfigStartupLoader> _log;

    public GameConfigStartupLoader(ILogger<GameConfigStartupLoader> log)
    {
        _log = log;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var sheet = BuiltInGameData.Sheet;

        GameConfigValidator.ValidateOrThrow(sheet);
        GameConfigRuntime.Apply(sheet);

        _log.LogInformation(
            "Game config sheet applied: {Version} (species={SpeciesCount}, gambits={GambitCount}, shop={ShopCount}).",
            sheet.Version,
            sheet.Species.Count,
            sheet.Gambits.Count,
            sheet.ShopItems.Count);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
