namespace Pocklings.Backend.Models;



// ── Requests ────────────────────────────────────────────────────────────────

public sealed record LoginRequest(string SessionTicket);

public sealed record CommandRequest(
    string CommandType,
    string PayloadJson,    // serialized command payload
    string ClientHash      // hash client had before this command
);

// ── Responses ────────────────────────────────────────────────────────────────

public sealed record LoginResponse(string Token);

public sealed record CommandResponse(
    string ServerHash,
    IReadOnlyList<string> UpdatedSlices
);

public sealed record ConflictResponse(
    string Error,
    string ServerHash,
    object FullState
);

public sealed record StateResponse(
    object State,
    string ServerHash
);

public sealed record ErrorResponse(string Error, string Detail);

// ── Batch Commit (offline turn replay) ──────────────────────────────────────

/// <summary>
/// Client sends all commands played during a floor, plus the hash it had
/// before the first command and the hash after the last command.
/// Server replays them all, validates the end hash, then commits.
/// </summary>
public sealed record BatchCommitRequest(
    string StartHash,
    IReadOnlyList<CommandEnvelope> Commands,
    string EndHash
);

/// <summary>A single serialized command in the batch.</summary>
public sealed record CommandEnvelope(
    string CommandType,
    string PayloadJson
);

public sealed record BatchCommitResponse(
    string ServerHash,
    bool   IsDesync    // true = client state was wrong, full rollback required
);

public sealed record BatchDesyncResponse(
    string Error,
    string ServerHash,
    object FullState
);
