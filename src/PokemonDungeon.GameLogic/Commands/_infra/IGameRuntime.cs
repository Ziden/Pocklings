using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Runtime composition root for command execution.
/// Holds logic services, config catalogs, and bootstrap creation of fresh game data.
/// </summary>
public interface IGameRuntime
{
    IGameLogic Logic { get; }
    IGameConfigs Configs { get; }

    /// <summary>Create a brand-new game data snapshot for the given account id.</summary>
    GameData CreateNewData(string accountId);
}
