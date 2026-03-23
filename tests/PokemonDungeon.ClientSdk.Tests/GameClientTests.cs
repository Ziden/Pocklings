using Moq;
using Pocklings.ClientSdk;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.ClientSdk.Tests;

public class GameClientTests
{
    private static GameData FreshState(string id = "player1")
        => GameData.CreateNew(id);

    private static Mock<IBackendClient> OkBackend(
        GameData? stateToReturn = null,
        string? serverHashOverride = null)
    {
        var state = stateToReturn ?? FreshState();
        var mock  = new Mock<IBackendClient>();

        mock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StateResult(state, StateHasher.Hash(state)));

        mock.Setup(b => b.SendCommandAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((string cmdType, string payload, string clientHash, CancellationToken _) =>
            {
                // simulate server confirming the same command
                var serverHash = serverHashOverride
                    ?? StateHasher.Hash(CommandRegistry.Deserialize(cmdType, payload).Execute(state).Data);
                return new CommandServerResult(true, serverHash, null);
            });

        return mock;
    }

    private static Mock<IBackendClient> ConflictBackend(
        GameData authoritativeState)
    {
        var mock = new Mock<IBackendClient>();
        var authHash = StateHasher.Hash(authoritativeState);

        mock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StateResult(authoritativeState, authHash));

        mock.Setup(b => b.SendCommandAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommandServerResult(false, authHash, authoritativeState));

        return mock;
    }

    // ── LoadStateAsync ────────────────────────────────────────────────────────

    [Fact]
    public async Task LoadStateAsync_SetsLocalState()
    {
        var state  = FreshState();
        var client = new GameClient(OkBackend(state).Object);

        var result = await client.LoadStateAsync();

        Assert.Equal(state.Player.AccountId, result.Get<PlayerState>().AccountId);
        Assert.Equal(state.Player.AccountId, client.LocalData.Player.AccountId);
    }

    [Fact]
    public async Task LoadStateAsync_SetsCorrectHash()
    {
        var state    = FreshState();
        var expected = StateHasher.Hash(state);
        var client   = new GameClient(OkBackend(state).Object);

        await client.LoadStateAsync();

        Assert.Equal(expected, client.LocalHash);
    }

    // ── Prediction (optimistic) ──────────────────────────────────────────────

    [Fact]
    public async Task SendCommand_AppliesPredictionBeforeServerReturns()
    {
        var state    = FreshState();
        var backMock = new Mock<IBackendClient>();

        var tcs = new TaskCompletionSource<CommandServerResult>();  // blocks until we release

        backMock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StateResult(state, StateHasher.Hash(state)));

        backMock.Setup(b => b.SendCommandAsync(
                    It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .Returns(tcs.Task);

        var client = new GameClient(backMock.Object);
        await client.LoadStateAsync();

        // Start command without awaiting — prediction should be applied synchronously
        var task = client.SendCommandAsync(new StartDungeonRun(Seed: 42));

        // Even though server hasn't responded, local state is predicted
        Assert.True(client.LocalData.DungeonRun.IsActive,
            "Prediction should set DungeonRun.IsActive immediately.");

        // Release the server call
        var predictedState = new StartDungeonRun(Seed: 42).Execute(state).Data;
        tcs.SetResult(new CommandServerResult(true, StateHasher.Hash(predictedState), null));

        await task;
    }

    // ── Successful command ────────────────────────────────────────────────────

    [Fact]
    public async Task SendCommand_OnSuccess_UpdatesLocalHash()
    {
        var state    = FreshState();
        var expected = StateHasher.Hash(new StartDungeonRun(Seed: 1).Execute(state).Data);

        var client = new GameClient(OkBackend(state).Object);
        await client.LoadStateAsync();

        var result = await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.Equal(expected, client.LocalHash);
        Assert.Equal(expected, result.ServerHash);
    }

    [Fact]
    public async Task SendCommand_OnSuccess_WasRolledBackIsFalse()
    {
        var state  = FreshState();
        var client = new GameClient(OkBackend(state).Object);
        await client.LoadStateAsync();

        var result = await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.False(result.WasRolledBack);
    }

    [Fact]
    public async Task SendCommand_StateReflectsCommand()
    {
        var state  = FreshState();
        var client = new GameClient(OkBackend(state).Object);
        await client.LoadStateAsync();

        await client.SendCommandAsync(new StartDungeonRun(Seed: 42));

        Assert.True(client.LocalData.DungeonRun.IsActive);
        Assert.Equal(1, client.LocalData.DungeonRun.CurrentFloor);
    }

    // ── Rollback (hash mismatch) ──────────────────────────────────────────────

    [Fact]
    public async Task SendCommand_OnConflict_WasRolledBackIsTrue()
    {
        var authoritativeState = FreshState("server-version");

        var client = new GameClient(ConflictBackend(authoritativeState).Object);
        // Manually set local state to differ from authoritative
        await client.LoadStateAsync();

        var result = await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.True(result.WasRolledBack);
    }

    [Fact]
    public async Task SendCommand_OnConflict_LocalStateIsReplacedWithServerState()
    {
        var authoritativeState = FreshState("server-version");
        var client             = new GameClient(ConflictBackend(authoritativeState).Object);
        await client.LoadStateAsync();

        // Override local state to simulate drift
        await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.Equal("server-version", client.LocalData.Player.AccountId);
    }

    [Fact]
    public async Task SendCommand_OnConflict_FiresRollbackOccurredEvent()
    {
        var authoritativeState = FreshState("server");
        var client             = new GameClient(ConflictBackend(authoritativeState).Object);
        await client.LoadStateAsync();

        GameData? rollbackData = null;
        client.RollbackOccurred += d => rollbackData = d;

        await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.NotNull(rollbackData);
        Assert.Equal("server", rollbackData!.Get<PlayerState>().AccountId);
    }

    [Fact]
    public async Task SendCommand_OnConflict_LocalHashMatchesServerHash()
    {
        var authoritativeState = FreshState("server");
        var expectedHash       = StateHasher.Hash(authoritativeState);
        var client             = new GameClient(ConflictBackend(authoritativeState).Object);
        await client.LoadStateAsync();

        await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.Equal(expectedHash, client.LocalHash);
    }

    // ── Prediction failure (invalid command) ──────────────────────────────────

    [Fact]
    public async Task SendCommand_InvalidCommand_ReturnsPredictionFailed()
    {
        var state  = FreshState();  // no active run
        var client = new GameClient(OkBackend(state).Object);
        await client.LoadStateAsync();

        // AbandonRun with no active run throws during prediction
        var result = await client.SendCommandAsync(new AbandonRun());

        Assert.True(result.PredictionFailed);
        Assert.NotNull(result.PredictionError);
    }

    [Fact]
    public async Task SendCommand_InvalidCommand_LocalStateUnchanged()
    {
        var state  = FreshState();
        var client = new GameClient(OkBackend(state).Object);
        await client.LoadStateAsync();

        await client.SendCommandAsync(new AbandonRun());

        // State should be unchanged (prediction failed before modification)
        Assert.False(client.LocalData.DungeonRun.IsActive);
    }

    // ── Sequential commands ───────────────────────────────────────────────────

    [Fact]
    public async Task MultipleCommands_ExecuteInOrder_StateIsCorrect()
    {
        var state     = FreshState();
        var backMock  = new Mock<IBackendClient>();

        // Server always confirms with hash of what client sends
        backMock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new StateResult(state, StateHasher.Hash(state)));

        backMock.Setup(b => b.SendCommandAsync(
                    It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((string t, string p, string h, CancellationToken _) =>
                    new CommandServerResult(true, "confirmed", null));

        var client = new GameClient(backMock.Object);
        await client.LoadStateAsync();

        await client.SendCommandAsync(new StartDungeonRun(Seed: 1));

        Assert.True(client.LocalData.DungeonRun.IsActive);
        Assert.Equal(1, client.LocalData.DungeonRun.CurrentFloor);

        await client.SendCommandAsync(new AbandonRun());

        Assert.False(client.LocalData.DungeonRun.IsActive);
    }

    // ── Session FSM: state transitions ────────────────────────────────────────

    private static Mock<IBackendClient> LoginBackend(GameData? state = null)
    {
        var s    = state ?? FreshState();
        var mock = new Mock<IBackendClient>();
        mock.Setup(b => b.LoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StateResult(s, StateHasher.Hash(s)));
        return mock;
    }

    [Fact]
    public void InitialState_IsUninitialized()
    {
        var client = new GameClient(OkBackend().Object);
        Assert.Equal(SessionState.Uninitialized, client.SessionState);
    }

    [Fact]
    public void StartGuestSession_TransitionsTo_GuestReady()
    {
        var client = new GameClient(OkBackend().Object);
        client.StartGuestSession();
        Assert.Equal(SessionState.GuestReady, client.SessionState);
    }

    [Fact]
    public async Task LoadStateAsync_TransitionsTo_ServerReady()
    {
        var client = new GameClient(OkBackend().Object);
        await client.LoadStateAsync();
        Assert.Equal(SessionState.ServerReady, client.SessionState);
    }

    [Fact]
    public async Task LoginAsync_ThenLoadState_TransitionsTo_ServerReady()
    {
        var client = new GameClient(LoginBackend().Object);
        await client.LoginAsync("ticket");
        Assert.Equal(SessionState.LoadingServerState, client.SessionState);
        await client.LoadStateAsync();
        Assert.Equal(SessionState.ServerReady, client.SessionState);
    }

    [Fact]
    public async Task LoginAsync_AuthFailed_TransitionsBack_ToUninitialized()
    {
        var mock = new Mock<IBackendClient>();
        mock.Setup(b => b.LoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Auth failed"));

        var client = new GameClient(mock.Object);
        await Assert.ThrowsAsync<Exception>(() => client.LoginAsync("bad-ticket"));
        Assert.Equal(SessionState.Uninitialized, client.SessionState);
    }

    [Fact]
    public async Task LoginAsync_AuthFailed_FiresSessionFailed()
    {
        var mock = new Mock<IBackendClient>();
        mock.Setup(b => b.LoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("bad token"));

        var client = new GameClient(mock.Object);
        string? capturedError = null;
        client.SessionFailed += e => capturedError = e;

        await Assert.ThrowsAsync<Exception>(() => client.LoginAsync("x"));

        Assert.Equal("bad token", capturedError);
    }

    [Fact]
    public async Task SendCommand_WhenUninitialized_ReturnsPredictionFailed()
    {
        var client = new GameClient(OkBackend().Object);
        // No session started — machine is Uninitialized.
        var result = await client.SendCommandAsync(new HealParty());
        Assert.True(result.PredictionFailed);
        Assert.Contains("Uninitialized", result.PredictionError);
    }

    [Fact]
    public async Task SendCommand_WhenAuthenticating_ReturnsPredictionFailed()
    {
        // Gate that keeps LoginAsync suspended until we're done asserting.
        var loginGate = new SemaphoreSlim(0, 1);
        var mock = new Mock<IBackendClient>();
        mock.Setup(b => b.LoginAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(loginGate.WaitAsync()); // pending Task; won't complete until Release()

        var client = new GameClient(mock.Object);
        // BeginLogin trigger fires synchronously inside LoginAsync before the first await,
        // so the machine is already in Authenticating when LoginAsync yields.
        var loginTask = client.LoginAsync("ticket");

        var result = await client.SendCommandAsync(new HealParty());
        Assert.True(result.PredictionFailed);
        Assert.Contains("Authenticating", result.PredictionError);

        // Unblock the login so the task finishes cleanly (AuthSucceeded → LoadingServerState).
        loginGate.Release();
        await loginTask;
    }

    [Fact]
    public void StartGuestSession_CalledTwice_RestartsSession_StateIsGuestReady()
    {
        var client = new GameClient(OkBackend().Object);
        client.StartGuestSession();
        var firstId = client.LocalData.Player.AccountId;

        client.StartGuestSession();
        Assert.Equal(SessionState.GuestReady, client.SessionState);
        Assert.NotEqual(firstId, client.LocalData.Player.AccountId); // brand-new state
    }

    [Fact]
    public async Task SessionStateChanged_FiresForEveryTransition_DuringLoadStateAsync()
    {
        var client     = new GameClient(OkBackend().Object);
        var transitions = new List<SessionState>();
        client.SessionStateChanged += s => transitions.Add(s);

        await client.LoadStateAsync();

        // Uninitialized → LoadingServerState → ServerReady
        Assert.Equal(new[] { SessionState.LoadingServerState, SessionState.ServerReady }, transitions);
    }

    [Fact]
    public void SessionStateChanged_FiresOnGuestSession()
    {
        var client     = new GameClient(OkBackend().Object);
        var transitions = new List<SessionState>();
        client.SessionStateChanged += s => transitions.Add(s);

        client.StartGuestSession();

        Assert.Equal(new[] { SessionState.GuestReady }, transitions);
    }

    [Fact]
    public async Task LoadStateAsync_Failed_TransitionsTo_Uninitialized()
    {
        var mock = new Mock<IBackendClient>();
        mock.Setup(b => b.GetStateAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("network down"));

        var client = new GameClient(mock.Object);
        string? capturedError = null;
        client.SessionFailed += e => capturedError = e;

        await Assert.ThrowsAsync<Exception>(() => client.LoadStateAsync());

        Assert.Equal(SessionState.Uninitialized, client.SessionState);
        Assert.Equal("network down", capturedError);
    }
}
