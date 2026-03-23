using System.Text.Json;
using System.Text.Json.Serialization;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.ClientSdk;

/// <summary>
/// Accumulates commands executed offline (during a dungeon floor) and flushes
/// them to the server as a single batch when the floor ends (stairs, death, quit).
///
/// Design:
///   • <see cref="Record"/> is called AFTER each successful local prediction.
///   • <see cref="FlushAsync"/> sends the batch in one HTTP call, validates the
///     server hash, and clears the queue on success.
///   • If the server desyncs, the caller receives the authoritative state and
///     is responsible for rolling back the client (same as single-command flow).
///
/// Thread safety: not thread-safe. All calls must be on the Godot main thread
/// (same constraint as <see cref="GameClient"/>).
/// </summary>
public sealed class LocalCommandQueue
{
    private readonly IBackendClient _backend;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters           = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Hash before the FIRST queued command — used as startHash in the batch
    private string _startHash = string.Empty;

    private readonly List<(string CommandType, string PayloadJson)> _pending = new();

    public LocalCommandQueue(IBackendClient backend)
    {
        _backend = backend;
    }

    /// <summary>How many commands are waiting to be flushed.</summary>
    public int Count => _pending.Count;

    /// <summary>True when at least one command has been recorded.</summary>
    public bool HasPending => _pending.Count > 0;

    /// <summary>
    /// Call once at the start of a floor with the current confirmed server hash.
    /// Clears any stale state from a previous floor.
    /// </summary>
    public void BeginSession(string confirmedServerHash)
    {
        _pending.Clear();
        _startHash = confirmedServerHash;
    }

    /// <summary>
    /// Record a command that was just successfully applied locally.
    /// </summary>
    public void Record(IGameCommand command)
    {
        var payload = JsonSerializer.Serialize(command, command.GetType(), _json);
        _pending.Add((command.CommandType, payload));
    }

    /// <summary>
    /// Send the entire pending batch to the server, validate the end hash,
    /// and clear the queue on success.
    /// </summary>
    /// <param name="localEndHash">
    ///   The hash of the local state AFTER the last recorded command.
    ///   The server will replay and compare against this.
    /// </param>
    public async Task<BatchCommitClientResult> FlushAsync(
        string localEndHash,
        CancellationToken ct = default)
    {
        if (_pending.Count == 0)
            throw new InvalidOperationException("Nothing to flush.");

        var result = await _backend.BatchCommitAsync(
            _startHash,
            _pending,
            localEndHash,
            ct);

        if (result.IsSuccess)
        {
            _pending.Clear();
            _startHash = result.ServerHash;
        }

        return result;
    }

    /// <summary>Discard all pending commands without sending them (e.g. on rollback).</summary>
    public void Clear()
    {
        _pending.Clear();
        _startHash = string.Empty;
    }
}
