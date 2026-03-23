using Stateless;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.ClientSdk;

/// <summary>
/// High-level client API for the Godot frontend (and tests).
///
/// Session lifecycle is enforced by an internal <see cref="StateMachine{TState,TTrigger}"/>.
/// See <see cref="SessionState"/> for the full state diagram.
///
/// Command workflow (only valid in <see cref="SessionState.GuestReady"/> or
/// <see cref="SessionState.ServerReady"/>):
///   1. Guard: reject if session is not ready.
///   2. Apply command to LocalState immediately (optimistic prediction, synchronous).
///   3. GuestReady: skip server, return immediately.
///   4. ServerReady: send command + pre-command hash to server asynchronously.
///   5. On success: update LocalHash to server-confirmed hash.
///   6. On hash conflict: replace LocalState with server authoritative state
///      and fire <see cref="RollbackOccurred"/>.
///
/// No locks on LocalState/LocalHash: all callers run on the same synchronization
/// context (Godot main thread), and predictions are applied synchronously before
/// the first await — there is never concurrent access.
/// </summary>
public sealed class GameClient
{
    private readonly IBackendClient                               _backend;
    private readonly StateMachine<SessionState, SessionTrigger>  _machine;
    private readonly IGameRuntime                                 _runtime;

    private GameData _localState;
    private string   _localHash  = string.Empty;

    // ── Public observable state ───────────────────────────────────────────────

    /// <summary>
    /// Per-slice reactive view of <see cref="LocalState"/>.
    /// Subscribe to individual properties instead of <see cref="GameStateChanged"/>
    /// to receive fine-grained notifications.
    /// </summary>
    public GameStateStore Store { get; } = new();

    /// <summary>The current session lifecycle state.</summary>
    public SessionState SessionState => _machine.State;

    /// <summary>The current in-memory (predicted) game data.</summary>
    public GameData LocalData => _localState;

    /// <summary>The hash corresponding to LocalState at last server confirmation (or prediction).</summary>
    public string LocalHash => _localHash;

    // ── Events ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Fires when the server rejects our prediction and rolls back to the authoritative state.
    /// </summary>
    public event Action<GameData>? RollbackOccurred;

    /// <summary>
    /// Fires on every session state transition with the new <see cref="SessionState"/>.
    /// Subscribers (e.g. <see cref="GameManager"/>) use this to derive IsLoading and notify the UI.
    /// </summary>
    public event Action<SessionState>? SessionStateChanged;

    /// <summary>
    /// Fires whenever <see cref="LocalState"/> is replaced — i.e. on initial guest/server
    /// load, on optimistic prediction, and on rollback.
    /// Does NOT fire when only <see cref="LocalHash"/> is updated (server hash confirmation).
    /// Subscribers (e.g. <see cref="GameManager"/>) use this as the single trigger
    /// for UI refreshes instead of manually tracking each write site.
    /// </summary>
    public event Action<GameData>? GameStateChanged;

    /// <summary>
    /// Fires once per domain event produced by a command prediction.
    /// Events are fired <em>after</em> <see cref="Store"/> and <see cref="GameStateChanged"/>
    /// have already been updated, but still synchronously before the first server
    /// <c>await</c> — subscribers receive instant feedback identical to the prediction.
    /// Not fired again on server confirmation or hash-only updates.
    /// </summary>
    public event Action<IDomainEvent>? DomainEventFired;

    /// <summary>
    /// Fires when a session operation (login, state load) fails.
    /// The exception has already been swallowed; the string is human-readable.
    /// </summary>
    public event Action<string>? SessionFailed;

    // ── Constructor ───────────────────────────────────────────────────────────

    public GameClient(IBackendClient backend, IGameRuntime? runtime = null)
    {
        _backend = backend;
        _runtime = runtime ?? PocklingGameRuntime.Default;
        _machine = BuildMachine();
        _localState = _runtime.CreateNewData(string.Empty);
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Starts a fully offline guest session with a fresh game state.
    /// Safe to call multiple times — resets any previous session first.
    /// </summary>
    public void StartGuestSession()
    {
        if (_machine.State != SessionState.Uninitialized)
            _machine.Fire(SessionTrigger.Reset);

        _machine.Fire(SessionTrigger.StartGuest);
        var data = _runtime.CreateNewData(Guid.NewGuid().ToString());
        SetLocalData(data, StateHasher.Hash(data));
    }

    /// <summary>
    /// Authenticates with a PlayFab session ticket.
    /// On success transitions to <see cref="SessionState.LoadingServerState"/>;
    /// call <see cref="LoadStateAsync"/> next to reach <see cref="SessionState.ServerReady"/>.
    /// On failure transitions back to <see cref="SessionState.Uninitialized"/> and fires
    /// <see cref="SessionFailed"/>, then re-throws so callers can chain.
    /// </summary>
    public async Task LoginAsync(string sessionTicket, CancellationToken ct = default)
    {
        _machine.Fire(SessionTrigger.BeginLogin);
        try
        {
            await _backend.LoginAsync(sessionTicket, ct);
            _machine.Fire(SessionTrigger.AuthSucceeded);
        }
        catch (Exception ex)
        {
            _machine.Fire(SessionTrigger.AuthFailed);
            SessionFailed?.Invoke(ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Loads authoritative game state from the server.
    /// If called from <see cref="SessionState.Uninitialized"/> the session transitions
    /// through <see cref="SessionState.LoadingServerState"/> to <see cref="SessionState.ServerReady"/>
    /// (direct load, no explicit login step required).
    /// If called after <see cref="LoginAsync"/> the machine is already in
    /// <see cref="SessionState.LoadingServerState"/> and just completes the transition.
    /// </summary>
    public async Task<GameData> LoadStateAsync(CancellationToken ct = default)
    {
        if (_machine.State == SessionState.Uninitialized)
            _machine.Fire(SessionTrigger.BeginLoad);

        try
        {
            var result = await _backend.GetStateAsync(ct);
            _machine.Fire(SessionTrigger.StateLoaded);
            SetLocalData(result.Data, result.Hash);
            return result.Data;
        }
        catch (Exception ex)
        {
            _machine.Fire(SessionTrigger.LoadFailed);
            SessionFailed?.Invoke(ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Dev-only shortcut: authenticates without a PlayFab session ticket by
    /// hitting <c>POST /dev/login</c>, then loads authoritative state.
    /// Returns <c>false</c> if the server is unreachable or does not expose the
    /// dev endpoint (i.e. we are not running against a dev server).
    /// Callers should fall back to <see cref="StartGuestSession"/> on false.
    /// </summary>
    public async Task<bool> DevLoginAsync(CancellationToken ct = default)
    {
        if (_machine.State != SessionState.Uninitialized)
            _machine.Fire(SessionTrigger.Reset);

        _machine.Fire(SessionTrigger.BeginLoad);
        try
        {
            bool ok = await _backend.DevLoginAsync(ct);
            if (!ok)
            {
                _machine.Fire(SessionTrigger.LoadFailed);
                return false;
            }

            var result = await _backend.GetStateAsync(ct);
            _machine.Fire(SessionTrigger.StateLoaded);
            SetLocalData(result.Data, result.Hash);
            return true;
        }
        catch
        {
            _machine.Fire(SessionTrigger.LoadFailed);
            return false;
        }
    }

    /// <summary>
    /// Sends a command: applies locally for instant feedback, then confirms with server.
    /// Only valid in <see cref="SessionState.GuestReady"/> or <see cref="SessionState.ServerReady"/>.
    /// Returns a <see cref="CommandResult"/> with <see cref="CommandResult.PredictionFailed"/> = true
    /// if called in any other state.
    /// </summary>
    public async Task<CommandResult> SendCommandAsync(IGameCommand command, CancellationToken ct = default)
    {
        // ── Guard: commands require an active session ─────────────────────────
        if (_machine.State != SessionState.GuestReady &&
            _machine.State != SessionState.ServerReady)
        {
            return new CommandResult(
                WasRolledBack:    false,
                PredictionFailed: true,
                PredictionError:  $"Cannot send commands in session state '{_machine.State}'.",
                FinalState:       _localState);
        }

        // ── 1. Optimistic prediction (synchronous, before any await) ──────────
        string         hashBeforeCommand = _localHash;
        CommandOutcome outcome;

        try
        {
            outcome = command.Execute(
                _localState.Fork(),
                _runtime.Logic,
                _runtime.Configs);
        }
        catch (Exception ex)
        {
            return new CommandResult(
                WasRolledBack:    false,
                PredictionFailed: true,
                PredictionError:  ex.Message,
                FinalState:       _localState);
        }

        ApplyOutcome(outcome); // sets Store + fires GameStateChanged + fires domain events

        // ── 2. Guest mode: skip server entirely ───────────────────────────────
        if (_machine.State == SessionState.GuestReady)
        {
            return new CommandResult(
                WasRolledBack:    false,
                PredictionFailed: false,
                FinalState:       _localState);
        }

        // ── 3. Serialize payload ──────────────────────────────────────────────
        var payloadJson = SerializeCommand(command);

        // ── 4. Send to server ─────────────────────────────────────────────────
        CommandServerResult serverResult;
        try
        {
            serverResult = await _backend.SendCommandAsync(
                command.CommandType,
                payloadJson,
                hashBeforeCommand,
                ct);
        }
        catch (Exception ex)
        {
            return new CommandResult(
                WasRolledBack:    false,
                PredictionFailed: false,
                NetworkError:     ex.Message,
                FinalState:       _localState);
        }

        // ── 5. Validate / rollback ────────────────────────────────────────────
        if (!serverResult.IsSuccess && serverResult.ConflictData is not null)
        {
            SetLocalData(serverResult.ConflictData, serverResult.ServerHash);
            RollbackOccurred?.Invoke(serverResult.ConflictData);

            return new CommandResult(
                WasRolledBack: true,
                FinalState:    serverResult.ConflictData,
                ServerHash:    serverResult.ServerHash);
        }

        // ── 6. Success: update hash to server-confirmed value ─────────────────
        _localHash = serverResult.ServerHash;

        return new CommandResult(
            WasRolledBack: false,
            FinalState:    _localState,
            ServerHash:    serverResult.ServerHash);
    }

    // ── FSM configuration ─────────────────────────────────────────────────────

    private StateMachine<SessionState, SessionTrigger> BuildMachine()
    {
        var m = new StateMachine<SessionState, SessionTrigger>(SessionState.Uninitialized);

        m.Configure(SessionState.Uninitialized)
            .Permit(SessionTrigger.StartGuest,  SessionState.GuestReady)
            .Permit(SessionTrigger.BeginLogin,  SessionState.Authenticating)
            .Permit(SessionTrigger.BeginLoad,   SessionState.LoadingServerState);

        m.Configure(SessionState.Authenticating)
            .Permit(SessionTrigger.AuthSucceeded, SessionState.LoadingServerState)
            .Permit(SessionTrigger.AuthFailed,    SessionState.Uninitialized);

        m.Configure(SessionState.LoadingServerState)
            .Permit(SessionTrigger.StateLoaded, SessionState.ServerReady)
            .Permit(SessionTrigger.LoadFailed,  SessionState.Uninitialized);

        m.Configure(SessionState.GuestReady)
            .Permit(SessionTrigger.Reset, SessionState.Uninitialized);

        m.Configure(SessionState.ServerReady)
            .Permit(SessionTrigger.Reset,     SessionState.Uninitialized)
            .Permit(SessionTrigger.BeginLoad, SessionState.LoadingServerState); // reconnect

        m.OnTransitioned(t => SessionStateChanged?.Invoke(t.Destination));

        return m;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters           = { new JsonStringEnumConverter() },
        // RequiredData is IReadOnlySet<Type> — not JSON-serializable; exclude from all command payloads.
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { static ti =>
            {
                foreach (var prop in ti.Properties)
                    if (prop.Name == "requiredData")
                        prop.ShouldSerialize = static (_, _) => false;
            }}
        }
    };

    private static string SerializeCommand(IGameCommand command)
        => JsonSerializer.Serialize((object)command, _jsonOptions);

    /// <summary>
    /// Core setter — assigns both local state fields and fires <see cref="GameStateChanged"/>.
    /// All writes to <c>_localState</c> must go through here.
    /// </summary>
    private void SetLocalData(GameData data, string hash)
    {
        _localState = data;
        _localHash  = hash;
        Store.Apply(data);                          // per-slice reactive notifications
        if (GameStateChanged is { } handler)          // lazy invocation when no subscriber
            handler(data);
    }

    /// <summary>
    /// Applies a <see cref="CommandOutcome"/>: calls <see cref="SetLocalData"/>
    /// then fires each domain event in order.
    /// </summary>
    private void ApplyOutcome(CommandOutcome outcome)
    {
        SetLocalData(outcome.Data, StateHasher.Hash(outcome.Data));
        foreach (var e in outcome.Events)
            DomainEventFired?.Invoke(e);
    }
}

/// <summary>Result of a SendCommandAsync call.</summary>
public sealed record CommandResult(
    bool      WasRolledBack,
    GameData  FinalState,
    string?   ServerHash       = null,
    bool      PredictionFailed = false,
    string?   PredictionError  = null,
    string?   NetworkError     = null
);
