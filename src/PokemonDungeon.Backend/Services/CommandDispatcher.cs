using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.Backend.Services;

/// <summary>
/// Orchestrates command execution:
/// 1. Load state from PlayFab
/// 2. Validate client hash against loaded state
/// 3. Reject privileged commands when not in Development
/// 4. Execute command (pure GameLogic)
/// 5. Persist changed keys to PlayFab
/// 6. Return server hash of new state
/// </summary>
public sealed class CommandDispatcher
{
    private readonly IPlayFabService              _playFab;
    private readonly ILogger<CommandDispatcher>   _logger;
    private readonly IHostEnvironment             _env;
    private readonly IGameRuntime                 _runtime;

    public CommandDispatcher(
        IPlayFabService            playFab,
        ILogger<CommandDispatcher> logger,
        IHostEnvironment           env,
        IGameRuntime?              runtime = null)
    {
        _playFab = playFab;
        _logger  = logger;
        _env     = env;
        _runtime = runtime ?? PocklingGameRuntime.Default;
    }

    public async Task<DispatchResult> DispatchAsync(
        string playFabId,
        IGameCommand command,
        string clientHash)
    {
        var dataBefore        = await _playFab.LoadGameDataAsync(playFabId);
        string serverHashBefore = StateHasher.Hash(dataBefore);

        if (!string.Equals(clientHash, serverHashBefore, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Hash mismatch for {PlayFabId}: client={Client} server={Server}",
                playFabId, clientHash, serverHashBefore);

            return DispatchResult.Conflict(serverHashBefore, dataBefore);
        }

        if (command.IsPrivileged && !_env.IsDevelopment())
        {
            _logger.LogWarning(
                "Privileged command '{Type}' rejected in non-Development environment for {PlayFabId}",
                command.CommandType, playFabId);
            throw new InvalidOperationException(
                $"Command '{command.CommandType}' is privileged and cannot run in this environment.");
        }

        IReadOnlySet<Type> changedSlices;
        GameData dataAfter;
        try
        {
            var restricted = dataBefore.Restrict(command.RequiredData);
            var outcome    = command.Execute(restricted, _runtime.Logic, _runtime.Configs);
            dataAfter      = outcome.Data;
            changedSlices  = dataAfter.WrittenTypes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Command {Type} failed for {PlayFabId}", command.CommandType, playFabId);
            throw;
        }

        await _playFab.SaveChangedSlicesAsync(playFabId, dataAfter, changedSlices);

        string serverHashAfter = StateHasher.Hash(dataAfter);
        return DispatchResult.Success(serverHashAfter, dataAfter, changedSlices);
    }
}

public sealed record DispatchResult
{
    public bool              IsSuccess     { get; init; }
    public string            ServerHash    { get; init; } = string.Empty;
    public GameData          Data          { get; init; } = null!;
    public IReadOnlySet<Type> ChangedSlices { get; init; } = new HashSet<Type>();

    public static DispatchResult Success(string hash, GameData data, IReadOnlySet<Type> changedSlices)
        => new() { IsSuccess = true,  ServerHash = hash, Data = data, ChangedSlices = changedSlices };

    public static DispatchResult Conflict(string hash, GameData data)
        => new() { IsSuccess = false, ServerHash = hash, Data = data };
}
