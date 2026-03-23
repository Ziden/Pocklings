namespace Pocklings.ClientSdk;

/// <summary>
/// The session lifecycle states of a <see cref="GameClient"/>.
///
/// State diagram:
/// <code>
///   Uninitialized ──StartGuest──────────────→ GuestReady
///   Uninitialized ──BeginLogin──────────────→ Authenticating
///   Uninitialized ──BeginLoad───────────────→ LoadingServerState
///
///   Authenticating ──AuthSucceeded──→ LoadingServerState
///   Authenticating ──AuthFailed─────→ Uninitialized
///
///   LoadingServerState ──StateLoaded──→ ServerReady
///   LoadingServerState ──LoadFailed───→ Uninitialized
///
///   GuestReady  ──Reset──→ Uninitialized
///   ServerReady ──Reset──→ Uninitialized
///   ServerReady ──BeginLoad──→ LoadingServerState   (reconnect)
/// </code>
/// </summary>
public enum SessionState
{
    /// <summary>No session has been started yet.</summary>
    Uninitialized,

    /// <summary>A login request is in flight (awaiting auth server response).</summary>
    Authenticating,

    /// <summary>Authentication succeeded; loading authoritative game state from server.</summary>
    LoadingServerState,

    /// <summary>Fully offline guest session. All commands run locally.</summary>
    GuestReady,

    /// <summary>Server-backed session; commands are predicted locally and confirmed remotely.</summary>
    ServerReady,
}

/// <summary>
/// Triggers that drive transitions in the <see cref="GameClient"/> session FSM.
/// Internal — callers use the public API methods instead.
/// </summary>
internal enum SessionTrigger
{
    /// <summary>Uninitialized → GuestReady.</summary>
    StartGuest,

    /// <summary>Uninitialized → Authenticating.</summary>
    BeginLogin,

    /// <summary>Authenticating → LoadingServerState.</summary>
    AuthSucceeded,

    /// <summary>Authenticating → Uninitialized.</summary>
    AuthFailed,

    /// <summary>Uninitialized OR ServerReady → LoadingServerState.</summary>
    BeginLoad,

    /// <summary>LoadingServerState → ServerReady.</summary>
    StateLoaded,

    /// <summary>LoadingServerState → Uninitialized.</summary>
    LoadFailed,

    /// <summary>GuestReady OR ServerReady → Uninitialized (e.g. for re-login).</summary>
    Reset,
}
