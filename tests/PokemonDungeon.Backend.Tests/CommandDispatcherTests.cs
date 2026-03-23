using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Pocklings.Backend.Services;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;

namespace Pocklings.Backend.Tests;

public class CommandDispatcherTests
{
    private static GameData FreshState(string id = "player1")
        => GameData.CreateNew(id);

    private static CommandDispatcher BuildDispatcher(IPlayFabService playFab, bool allowPrivileged = true)
    {
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName)
           .Returns(allowPrivileged ? Environments.Development : Environments.Production);
        return new(playFab, new Mock<ILogger<CommandDispatcher>>().Object, env.Object);
    }

    // ── Success path ────────────────────────────────────────────────────────

    [Fact]
    public async Task Dispatch_WhenHashMatches_ReturnsSuccess()
    {
        var state   = FreshState();
        var hash    = StateHasher.Hash(state);
        var command = new StartDungeonRun(Seed: 42);

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);
        playFabMock.Setup(p => p.SaveChangedSlicesAsync("player1", It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
                   .Returns(Task.CompletedTask);

        var dispatcher = BuildDispatcher(playFabMock.Object);
        var result     = await dispatcher.DispatchAsync("player1", command, hash);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.ServerHash);
        Assert.NotEmpty(result.ServerHash);
    }

    [Fact]
    public async Task Dispatch_WhenHashMatches_PersistsChangedState()
    {
        var state   = FreshState();
        var hash    = StateHasher.Hash(state);
        var command = new StartDungeonRun(Seed: 1);

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);
        playFabMock.Setup(p => p.SaveChangedSlicesAsync("player1", It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
                   .Returns(Task.CompletedTask);

        var dispatcher = BuildDispatcher(playFabMock.Object);
        await dispatcher.DispatchAsync("player1", command, hash);

        playFabMock.Verify(
            p => p.SaveChangedSlicesAsync("player1", It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()),
            Times.Once);
    }

    [Fact]
    public async Task Dispatch_WhenHashMatches_ServerHashReflectsNewState()
    {
        var state   = FreshState();
        var hash    = StateHasher.Hash(state);
        var command = new StartDungeonRun(Seed: 42);

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);
        playFabMock.Setup(p => p.SaveChangedSlicesAsync(It.IsAny<string>(), It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
                   .Returns(Task.CompletedTask);

        var result     = await BuildDispatcher(playFabMock.Object).DispatchAsync("player1", command, hash);
        var expected   = StateHasher.Hash(command.Execute(state).Data);

        Assert.Equal(expected, result.ServerHash);
    }

    // ── Hash mismatch (conflict) path ─────────────────────────────────────

    [Fact]
    public async Task Dispatch_WhenHashMismatches_ReturnsConflict()
    {
        var state = FreshState();

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);

        var result = await BuildDispatcher(playFabMock.Object)
            .DispatchAsync("player1", new StartDungeonRun(Seed: 1), clientHash: "wrong-hash");

        Assert.False(result.IsSuccess);
        Assert.Equal(StateHasher.Hash(state), result.ServerHash);
    }

    [Fact]
    public async Task Dispatch_WhenHashMismatches_DoesNotPersist()
    {
        var state = FreshState();

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);

        await BuildDispatcher(playFabMock.Object)
            .DispatchAsync("player1", new StartDungeonRun(Seed: 1), clientHash: "wrong-hash");

        playFabMock.Verify(
            p => p.SaveChangedSlicesAsync(It.IsAny<string>(), It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()),
            Times.Never);
    }

    [Fact]
    public async Task Dispatch_WhenHashMismatches_ReturnsCurrentServerState()
    {
        var state = FreshState();

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);

        var result = await BuildDispatcher(playFabMock.Object)
            .DispatchAsync("player1", new StartDungeonRun(Seed: 1), clientHash: "wrong-hash");

        Assert.Equal(state.Player.AccountId, result.Data.Get<PlayerState>().AccountId);
    }

    // ── Command failure path ───────────────────────────────────────────────

    [Fact]
    public async Task Dispatch_WhenCommandThrows_PropagatesException()
    {
        var state = FreshState();
        var hash  = StateHasher.Hash(state);

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BuildDispatcher(playFabMock.Object)
                .DispatchAsync("player1", new AbandonRun(), hash));
    }

    [Fact]
    public async Task Dispatch_WhenCommandThrows_DoesNotPersist()
    {
        var state = FreshState();
        var hash  = StateHasher.Hash(state);

        var playFabMock = new Mock<IPlayFabService>();
        playFabMock.Setup(p => p.LoadGameDataAsync("player1")).ReturnsAsync(state);

        try { await BuildDispatcher(playFabMock.Object).DispatchAsync("player1", new AbandonRun(), hash); }
        catch { /* expected */ }

        playFabMock.Verify(
            p => p.SaveChangedSlicesAsync(It.IsAny<string>(), It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()),
            Times.Never);
    }

    // ── Determinism ────────────────────────────────────────────────────────

    [Fact]
    public async Task Dispatch_SameCommandSameHash_ProducesSameHash()
    {
        var state = FreshState();
        var hash  = StateHasher.Hash(state);

        GameData? savedData = null;
        var mock1 = new Mock<IPlayFabService>();
        mock1.Setup(p => p.LoadGameDataAsync("p1")).ReturnsAsync(state);
        mock1.Setup(p => p.SaveChangedSlicesAsync("p1", It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
             .Callback<string, GameData, IReadOnlySet<Type>>((_, data, _) => savedData = data)
             .Returns(Task.CompletedTask);

        var r1 = await BuildDispatcher(mock1.Object).DispatchAsync("p1", new StartDungeonRun(Seed: 7), hash);

        var mock2 = new Mock<IPlayFabService>();
        mock2.Setup(p => p.LoadGameDataAsync("p2")).ReturnsAsync(FreshState("player1"));
        mock2.Setup(p => p.SaveChangedSlicesAsync(It.IsAny<string>(), It.IsAny<GameData>(), It.IsAny<IReadOnlySet<Type>>()))
             .Returns(Task.CompletedTask);

        var r2 = await BuildDispatcher(mock2.Object).DispatchAsync("p2", new StartDungeonRun(Seed: 7), hash);

        Assert.Equal(r1.ServerHash, r2.ServerHash);
    }
}
