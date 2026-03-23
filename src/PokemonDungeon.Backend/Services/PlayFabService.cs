using PlayFab;
using PlayFab.ServerModels;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.Backend.Services;

/// <summary>
/// Talks to PlayFab Server API.
/// Each slice is stored as a separate key in user readonly data.
/// All public methods work in terms of <see cref="GameData"/>.
/// </summary>
public sealed class PlayFabService : IPlayFabService
{
    private readonly ILogger<PlayFabService> _logger;
    private readonly IGameRuntime _runtime;

    public PlayFabService(ILogger<PlayFabService> logger, IGameRuntime? runtime = null)
    {
        _logger = logger;
        _runtime = runtime ?? PocklingGameRuntime.Default;
    }

    public async Task<GameData> LoadGameDataAsync(string playFabId)
    {
        var request = new GetUserDataRequest
        {
            PlayFabId = playFabId,
            Keys      = [.. GameData.Slices.Where(s => s.Persisted).Select(s => s.StorageKey)]
        };

        var result = await PlayFabServerAPI.GetUserReadOnlyDataAsync(request);
        if (result.Error is not null)
            throw new InvalidOperationException($"PlayFab error: {result.Error.ErrorMessage}");

        var raw  = result.Result.Data;
        var data = _runtime.CreateNewData(playFabId);
        foreach (var slice in GameData.Slices.Where(s => s.Persisted))
        {
            if (raw.TryGetValue(slice.StorageKey, out var entry))
                data.SetUntyped(slice.SliceType, GameStateSerializer.Deserialize(entry.Value, slice.SliceType));
        }
        return data.Fork();
    }

    public async Task SaveChangedSlicesAsync(string playFabId, GameData data, IReadOnlySet<Type> changedSlices)
    {
        var updates = new Dictionary<string, string>();

        foreach (var slice in GameData.Slices.Where(s => s.Persisted && changedSlices.Contains(s.SliceType)))
            updates[slice.StorageKey] = GameStateSerializer.SerializeSlice(data.GetRaw(slice.SliceType), slice.SliceType);

        if (updates.Count == 0)
        {
            _logger.LogDebug("No changes to persist for {PlayFabId}", playFabId);
            return;
        }

        var request = new UpdateUserDataRequest
        {
            PlayFabId = playFabId,
            Data      = updates
        };

        var result = await PlayFabServerAPI.UpdateUserReadOnlyDataAsync(request);
        if (result.Error is not null)
            throw new InvalidOperationException($"PlayFab error: {result.Error.ErrorMessage}");

        _logger.LogInformation("Saved keys [{Keys}] for {PlayFabId}",
            string.Join(", ", updates.Keys), playFabId);
    }

    public async Task<GameData> CreateNewGameDataAsync(string playFabId)
    {
        var data            = _runtime.CreateNewData(playFabId);
        var allPersisted    = GameData.Slices.Where(s => s.Persisted).Select(s => s.SliceType).ToHashSet();
        await SaveChangedSlicesAsync(playFabId, data, allPersisted);
        return data;
    }

    public async Task<string> AuthenticateSessionTicketAsync(string sessionTicket)
    {
        var request = new AuthenticateSessionTicketRequest { SessionTicket = sessionTicket };
        var result  = await PlayFabServerAPI.AuthenticateSessionTicketAsync(request);

        if (result.Error is not null)
            throw new UnauthorizedAccessException($"Invalid session ticket: {result.Error.ErrorMessage}");

        return result.Result.UserInfo!.PlayFabId!;
    }
}
