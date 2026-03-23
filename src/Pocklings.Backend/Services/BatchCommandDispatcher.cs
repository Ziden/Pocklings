using Pocklings.Backend.Models;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.Backend.Services;

/// <summary>
/// Replays a batch of commands (produced by offline client gameplay) against
/// the authoritative server state, validates the end hash, and commits once.
///
/// This enables the "1 network trip per floor" architecture:
///   Client plays N turns offline → sends (startHash, commands[], endHash)
///   Server replays → if hash matches → saves → returns confirmation
/// </summary>
public sealed class BatchCommandDispatcher
{
    private readonly IPlayFabService                 _playFab;
    private readonly ILogger<BatchCommandDispatcher> _logger;
    private readonly IHostEnvironment                _env;
    private readonly IGameRuntime                    _runtime;

    public BatchCommandDispatcher(
        IPlayFabService                  playFab,
        ILogger<BatchCommandDispatcher>  logger,
        IHostEnvironment                 env,
        IGameRuntime?                    runtime = null)
    {
        _playFab = playFab;
        _logger  = logger;
        _env     = env;
        _runtime = runtime ?? PocklingGameRuntime.Default;
    }

    public async Task<BatchDispatchResult> CommitAsync(
        string playFabId,
        BatchCommitRequest request,
        CancellationToken ct = default)
    {
        // ── 1. Load authoritative state ───────────────────────────────────────
        var current = await _playFab.LoadGameDataAsync(playFabId);
        var serverStartHash = StateHasher.Hash(current);

        if (!string.Equals(serverStartHash, request.StartHash, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "BatchCommit start-hash mismatch for {Id}: client={C} server={S}",
                playFabId, request.StartHash, serverStartHash);

            return BatchDispatchResult.Desync(serverStartHash, current);
        }

        // ── 2. Replay every command in sequence ───────────────────────────────
        var changedSlices = new HashSet<Type>();
        int appliedCount = 0;

        foreach (var envelope in request.Commands)
        {
            IGameCommand command;
            try
            {
                command = CommandRegistry.Deserialize(envelope.CommandType, envelope.PayloadJson ?? "{}");
            }
            catch (NotSupportedException ex)
            {
                _logger.LogError(ex, "Unknown command '{Type}' in batch at index {I}", envelope.CommandType, appliedCount);
                return BatchDispatchResult.Desync(serverStartHash, current);
            }

            if (command.IsPrivileged && !_env.IsDevelopment())
            {
                _logger.LogWarning(
                    "Privileged command '{Type}' in batch rejected for {Id}", command.CommandType, playFabId);
                return BatchDispatchResult.Desync(serverStartHash, current);
            }

            try
            {
                var restricted = current.Restrict(command.RequiredData);
                var outcome    = command.Execute(restricted, _runtime.Logic, _runtime.Configs);
                changedSlices.UnionWith(outcome.Data.WrittenTypes);
                current = outcome.Data.Fork();   // merge writes into snapshot for next command
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Command '{T}' at index {I} threw during batch replay for {Id}",
                    envelope.CommandType, appliedCount, playFabId);
                return BatchDispatchResult.Desync(serverStartHash, current);
            }

            appliedCount++;
        }

        // ── 3. Validate end hash ──────────────────────────────────────────────
        var serverEndHash = StateHasher.Hash(current);

        if (!string.Equals(serverEndHash, request.EndHash, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "BatchCommit end-hash mismatch for {Id} after {N} commands: client={C} server={S}",
                playFabId, appliedCount, request.EndHash, serverEndHash);

            return BatchDispatchResult.Desync(serverEndHash, current);
        }

        // ── 4. Persist (only the slices written across the batch) ─────────────
        await _playFab.SaveChangedSlicesAsync(playFabId, current, changedSlices);

        _logger.LogInformation(
            "BatchCommit OK for {Id}: {N} commands, slices={K}",
            playFabId, appliedCount, string.Join(",", changedSlices.Select(t => t.Name)));

        return BatchDispatchResult.Ok(serverEndHash, current, changedSlices);
    }
}

public sealed record BatchDispatchResult
{
    public bool             IsSuccess     { get; init; }
    public string           ServerHash    { get; init; } = string.Empty;
    public GameData         Data          { get; init; } = null!;
    public IReadOnlySet<Type> ChangedSlices { get; init; } = new HashSet<Type>();

    public static BatchDispatchResult Ok(string hash, GameData data, IReadOnlySet<Type> slices)
        => new() { IsSuccess = true,  ServerHash = hash, Data = data, ChangedSlices = slices };

    public static BatchDispatchResult Desync(string serverHash, GameData data)
        => new() { IsSuccess = false, ServerHash = serverHash, Data = data };
}
