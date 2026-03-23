using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.ClientSdk;

/// <summary>Abstraction over the backend HTTP API, allowing mock injection in tests.</summary>
public interface IBackendClient
{
    /// <summary>Loads the authoritative game state from the server.</summary>
    Task<StateResult> GetStateAsync(CancellationToken ct = default);

    /// <summary>
    /// Sends a command to the server.
    /// Returns the server hash and, on conflict, the full authoritative state.
    /// </summary>
    Task<CommandServerResult> SendCommandAsync(
        string commandType,
        string payloadJson,
        string clientHash,
        CancellationToken ct = default);

    /// <summary>Authenticates with a PlayFab session ticket and stores the JWT.</summary>
    Task LoginAsync(string sessionTicket, CancellationToken ct = default);

    /// <summary>
    /// Dev-only: authenticates without a session ticket (hits POST /dev/login).
    /// Falls back gracefully if the endpoint does not exist (non-dev server).
    /// </summary>
    Task<bool> DevLoginAsync(CancellationToken ct = default);

    /// <summary>
    /// Sends an entire batch of offline commands to the server in one HTTP call.
    /// The server replays them, validates the end hash, and commits atomically.
    /// Returns the confirmed server hash or a desync result.
    /// </summary>
    Task<BatchCommitClientResult> BatchCommitAsync(
        string startHash,
        IReadOnlyList<(string CommandType, string PayloadJson)> commands,
        string endHash,
        CancellationToken ct = default);
}

public sealed record StateResult(GameData Data, string Hash);

public sealed record CommandServerResult(
    bool IsSuccess,
    string ServerHash,
    GameData? ConflictData   // only set on hash mismatch (409)
);

public sealed record BatchCommitClientResult(
    bool      IsSuccess,
    string    ServerHash,
    GameData? ConflictData   // set when server desyncs and forces a rollback
);
