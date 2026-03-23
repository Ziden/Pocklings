using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Concrete runtime composition for this game.
/// Keeps logic/config wiring in one place and provides fresh-game bootstrap data.
/// </summary>
public sealed class PocklingGameRuntime : IGameRuntime
{
    public static PocklingGameRuntime Default { get; } =
        new(PocklingGameLogic.Default, PocklingGameConfigs.Default);

    public IGameLogic Logic { get; }
    public IGameConfigs Configs { get; private set; }

    public PocklingGameRuntime(IGameLogic logic, IGameConfigs configs)
    {
        Logic = logic;
        Configs = configs;
    }

    public GameData CreateNewData(string accountId)
        => GameData.CreateNew(accountId, Configs);

    /// <summary>
    /// Swaps runtime catalogs while preserving the same runtime object reference.
    /// Useful for startup config reload without invalidating injected singletons.
    /// </summary>
    public void ReplaceConfigs(IGameConfigs configs)
    {
        Configs = configs;
    }
}
