using Pocklings.GameLogic.Models;

namespace Pocklings.Backend.Services;

/// <summary>Abstraction over PlayFab user data operations (Server API).</summary>
public interface IPlayFabService
{
    /// <summary>Loads per-slice data for <paramref name="playFabId"/> and returns it as a <see cref="GameData"/>.</summary>
    Task<GameData> LoadGameDataAsync(string playFabId);

    /// <summary>Persists only the <paramref name="changedSlices"/> to PlayFab user readonly data.</summary>
    Task SaveChangedSlicesAsync(string playFabId, GameData data, IReadOnlySet<Type> changedSlices);

    /// <summary>Creates an initial save in PlayFab for a new account and returns the resulting <see cref="GameData"/>.</summary>
    Task<GameData> CreateNewGameDataAsync(string playFabId);

    /// <summary>Validates a PlayFab session ticket and returns the PlayFab ID.</summary>
    Task<string> AuthenticateSessionTicketAsync(string sessionTicket);
}
