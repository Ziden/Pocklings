using Pocklings.ClientSdk;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Contract for the game-session singleton.
///
/// Scene code depends on this interface rather than the concrete
/// <see cref="GameManager"/> class, which allows:
///   • Mock injection in xUnit / GdUnit4 tests.
///   • Alternative implementations (spectator, replay, multiplayer split-screen).
///   • Incremental scene-by-scene migration without touching GameManager.
///
/// Usage in a scene:
///   private IGameManager _gm = null!;
///   public override void _Ready()
///   {
///       _gm = GameManager.Instance;   // default: live singleton
///       _gm.StateChanged += Refresh;
///   }
/// </summary>
public interface IGameManager
{
    // ── Notifications ─────────────────────────────────────────────────────────

    /// <summary>
    /// Fires after any state mutation: guest session started, state loaded,
    /// command prediction applied, or server confirmation received.
    /// </summary>
    event Action StateChanged;

    /// <summary>
    /// Fires when the server rejects local prediction and rolls back to the
    /// authoritative state.  UI should fully rebuild when this fires.
    /// </summary>
    event Action RollbackOccurred;

    /// <summary>
    /// Fires when an operation fails: prediction error, network error,
    /// or any other non-fatal failure that should be surfaced to the player.
    /// </summary>
    event Action<string> CommandFailed;

    /// <summary>
    /// Fires once per domain event produced by a command prediction, synchronously
    /// before the first server <c>await</c> — subscribers receive instant feedback.
    /// Use this for one-shot reactions (animations, audio, popups) rather than
    /// re-rendering stored state.
    /// </summary>
    event Action<IDomainEvent> DomainEventFired;

    // ── State ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Per-slice reactive view of the current game state.
    /// Subscribe to individual properties (e.g. <c>Store.Party.Changed</c>)
    /// instead of <see cref="StateChanged"/> to receive fine-grained notifications.
    /// </summary>
    GameStateStore Store { get; }

    /// <summary>
    /// The current in-memory (optimistically predicted) game data.
    /// <c>null</c> before a session has been started or loaded.
    /// </summary>
    GameData? CurrentData { get; }

    /// <summary>True while an async server operation (LoadState, Login) is in flight.</summary>
    bool IsLoading { get; }

    /// <summary>
    /// Read-only configuration container used by UI and presentation layers.
    /// Exposed here to avoid static config lookups from scene/presenter code.
    /// </summary>
    IGameConfigs Configs { get; }

    // ── Commands ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Starts a fully offline guest session with a fresh game state.
    /// No backend required; all commands run locally.
    /// Fires <see cref="StateChanged"/> synchronously before returning.
    /// </summary>
    void StartGuestSession();

    /// <summary>
    /// Authenticates with a PlayFab session ticket and loads authoritative
    /// server state.  Fires <see cref="StateChanged"/> once loading completes,
    /// or <see cref="CommandFailed"/> on error.
    /// </summary>
    void Login(string sessionTicket);

    /// <summary>
    /// Applies a command optimistically (synchronous prediction) and confirms
    /// with the server asynchronously.
    ///
    /// • The returned <see cref="Task{T}"/> completes when server confirmation
    ///   (or a network/conflict error) is received.
    /// • Callers that only need the immediate prediction can discard the task:
    ///   <c>_ = _gm.SendCommand(cmd);</c>
    /// • On prediction or network failure, <see cref="CommandFailed"/> is fired
    ///   and the result contains the error details.
    /// • On hash conflict the server wins: <see cref="RollbackOccurred"/> fires.
    ///
    /// NOTE: <see cref="GameClient.SendCommandAsync"/> applies prediction
    /// synchronously before its first <c>await</c>, so <see cref="CurrentData"/>
    /// already reflects the command immediately after this call returns — no need
    /// to await the task just to read updated state.
    /// </summary>
    Task<CommandResult> SendCommand(IGameCommand command);

    /// <summary>
    /// Dev-only: resets the save to a fresh state via <c>POST /dev/cheat/reset</c>.
    /// Only works when connected to a dev server; no-op if the endpoint is absent.
    /// Fires <see cref="StateChanged"/> with the new state on success.
    /// </summary>
    void DevCheatReset();
}
