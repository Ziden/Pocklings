using Godot;
using Pocklings.ClientSdk;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GodotClient;

/// <summary>
/// Global singleton (AutoLoad) that holds the GameClient and acts as the
/// single source of truth for game state in the Godot layer.
///
/// Scenes should depend on the <see cref="IGameManager"/> interface wherever
/// possible — that enables mock injection in tests and alternative
/// implementations without touching scene code.
///
/// <c>GameManager.Instance</c> is the live singleton and always implements
/// <see cref="IGameManager"/>.
/// </summary>
public partial class GameManager : Node, IGameManager
{
    // ── Singleton accessor ───────────────────────────────────────────────────
    public static GameManager Instance { get; private set; } = null!;

    // ── Godot signals (kept for GdUnit4 AwaitSignalOn compatibility) ─────────
    [Signal] public delegate void StateChangedEventHandler();
    [Signal] public delegate void RollbackOccurredEventHandler();
    [Signal] public delegate void CommandFailedEventHandler(string error);

    // ── IGameManager explicit event implementation ────────────────────────────
    // These C# Action events mirror the Godot signals.  Code that holds an
    // IGameManager reference (e.g. test mocks, future DI) subscribes here.
    // Both are fired together via the Fire* helpers below.
    private event Action?         _ifcStateChanged;
    private event Action?         _ifcRollback;
    private event Action<string>? _ifcCommandFailed;

    event Action IGameManager.StateChanged
    {
        add    => _ifcStateChanged   += value;
        remove => _ifcStateChanged   -= value;
    }
    event Action IGameManager.RollbackOccurred
    {
        add    => _ifcRollback       += value;
        remove => _ifcRollback       -= value;
    }
    event Action<string> IGameManager.CommandFailed
    {
        add    => _ifcCommandFailed  += value;
        remove => _ifcCommandFailed  -= value;
    }

    // ── Public state (read from scenes) ──────────────────────────────────────
    public GameStateStore Store      => _client!.Store;
    public GameData?  CurrentData  => _client?.LocalData;
    public GameData?  CurrentState => CurrentData;
    public IGameConfigs Configs => _runtime.Configs;

    // Forward domain events from GameClient directly — no buffering needed.
    public event Action<IDomainEvent> DomainEventFired
    {
        add    => _client!.DomainEventFired += value;
        remove => _client!.DomainEventFired -= value;
    }

    /// <summary>
    /// True while an async server operation (Login or state fetch) is in flight.
    /// Computed directly from the underlying <see cref="GameClient.SessionState"/> —
    /// no manual bool tracking required.
    /// </summary>
    public bool IsLoading =>
        _client?.SessionState is SessionState.Authenticating
                               or SessionState.LoadingServerState;

    /// <summary>The current session lifecycle state (read-only mirror of GameClient).</summary>
    public SessionState SessionState => _client?.SessionState ?? SessionState.Uninitialized;

    // ── Private fields ───────────────────────────────────────────────────────
    private GameClient? _client;
    private IGameRuntime _runtime = PocklingGameRuntime.Default;

    /// <summary>
    /// Base URL of the backend API.
    /// Set this in the Godot inspector (GameManager AutoLoad node) or via
    /// project settings to switch dev / staging / production without recompiling.
    /// </summary>
    [Export] public string BackendBaseUrl { get; set; } = "http://localhost:5000";

    // ── Lifecycle ─────────────────────────────────────────────────────────────
    public override void _Ready()
    {
        Instance = this;

        var http       = new System.Net.Http.HttpClient { BaseAddress = new System.Uri(BackendBaseUrl) };
        var backendRaw = new BackendHttpClient(http);

        _runtime = PocklingGameRuntime.Default;
        _client = new GameClient(backendRaw, _runtime);
        _client.GameStateChanged    += _ => FireStateChanged();
        _client.RollbackOccurred    += OnClientRollback;
        _client.SessionStateChanged += OnSessionStateChanged;
        _client.SessionFailed       += OnSessionFailed;
    }

    // ── Public API (implements IGameManager) ──────────────────────────────────

    /// <summary>Called by BootScene on startup. Loads authoritative state.</summary>
    public async void LoadState()
    {
        try { await _client!.LoadStateAsync(); }
        catch { /* surfaced via OnSessionFailed → FireCommandFailed */ }
    }

    /// <summary>Login with PlayFab session ticket (called from BootScene).</summary>
    public async void Login(string sessionTicket)
    {
        if (string.IsNullOrWhiteSpace(sessionTicket))
        {
            // Try the dev server first — gives us persistent saves without PlayFab.
            // Falls back to a fresh guest session if the backend is unreachable.
            bool devOk = await _client!.DevLoginAsync();
            if (!devOk)
            {
                GD.Print("[GameManager] Dev login unavailable — starting guest session.");
                StartGuestSession();
            }
            return;
        }

        try
        {
            await _client!.LoginAsync(sessionTicket);
            LoadState();
        }
        catch
        {
            // Error already surfaced to the UI via OnSessionFailed → FireCommandFailed.
        }
    }

    /// <summary>
    /// Starts an offline guest session with a brand-new game state.
    /// No backend required — all commands run locally.
    /// </summary>
    public void StartGuestSession()
    {
        _client!.StartGuestSession();
        GD.Print("[GameManager] Guest session started.");
    }

    /// <summary>
    /// Applies a command optimistically (synchronous prediction) and confirms
    /// with the server asynchronously.
    ///
    /// The returned Task completes when server confirmation is received.
    /// Callers that only need the immediate prediction may discard it:
    ///   <c>_ = GameManager.Instance.SendCommand(cmd);</c>
    ///
    /// <see cref="GameClient.SendCommandAsync"/> applies prediction synchronously
    /// before its first <c>await</c> and fires <see cref="GameClient.GameStateChanged"/>,
    /// which propagates to <see cref="IGameManager.StateChanged"/> immediately —
    /// no need to await the task just to read updated state.
    /// </summary>
    public async Task<CommandResult> SendCommand(IGameCommand command)
    {
        try
        {
            var result = await _client!.SendCommandAsync(command);

            if (result.PredictionFailed)
            {
                FireCommandFailed(result.PredictionError ?? "Prediction failed");
            }
            else if (!string.IsNullOrEmpty(result.NetworkError))
            {
                GD.PrintErr($"[GameManager] Network error: {result.NetworkError}");
                FireCommandFailed(result.NetworkError!);
            }
            // GameStateChanged already fired inside GameClient for prediction and rollback.
            // Server-confirmation (hash-only update) does not change LocalState — no signal needed.

            return result;
        }
        catch (System.Exception ex)
        {
            GD.PrintErr($"[GameManager] SendCommand failed unexpectedly: {ex.Message}");
            FireCommandFailed(ex.Message);
            return new CommandResult(WasRolledBack: false,
                FinalState:       CurrentData ?? _runtime.CreateNewData(string.Empty),
                PredictionFailed: true,
                PredictionError:  ex.Message);
        }
    }

    /// <summary>
    /// Dev-only: resets the save on the server to a fresh account via
    /// <see cref="CheatResetSave"/> — a privileged command that the server
    /// accepts only in Development environment.
    /// </summary>
    public void DevCheatReset() => _ = SendCommand(new CheatResetSave());

    // ── Private fire helpers ──────────────────────────────────────────────────
    // Always call these instead of EmitSignal directly so that both the Godot
    // signal (for AwaitSignalOn in GdUnit4) and the IGameManager C# events
    // (for mock injection / tests) are fired together.

    private void FireStateChanged()
    {
        EmitSignal(SignalName.StateChanged);
        _ifcStateChanged?.Invoke();
    }

    private void FireRollbackOccurred()
    {
        EmitSignal(SignalName.RollbackOccurred);
        _ifcRollback?.Invoke();
    }

    private void FireCommandFailed(string error)
    {
        EmitSignal(SignalName.CommandFailed, error);
        _ifcCommandFailed?.Invoke(error);
    }

    // ── Private callbacks ─────────────────────────────────────────────────────
    private void OnClientRollback(GameData data)
    {
        GD.Print("[GameManager] Rollback triggered by server.");
        // FireStateChanged() is already called via GameStateChanged → SetLocalState
        // inside GameClient before RollbackOccurred fires.
        FireRollbackOccurred();
    }

    private void OnSessionStateChanged(SessionState newState)
    {
        // IsLoading is computed from SessionState — no action needed here.
        // Exposed so that future UI scenes can observe session transitions
        // directly (e.g. show "Authenticating..." vs "Loading world...").
        GD.Print($"[GameManager] Session: {newState}");
    }

    private void OnSessionFailed(string error)
    {
        GD.PrintErr($"[GameManager] Session error: {error}");
        FireCommandFailed(error);
    }
}
