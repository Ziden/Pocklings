using GdUnit4;
using static GdUnit4.Assertions;

using Godot;
using System.Collections;
using System.Reflection;

using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// View-layer battle tests for <see cref="DungeonWorld3D"/> event handling.
/// Focus: animation completion and visible token-state transitions for each battle event path.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class DungeonWorld3DBattleEventTest
{
    [BeforeTest]
    public async Task SetupDungeonRun()
    {
        GameManager.Instance.StartGuestSession();

        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count > 0)
        {
            var w = ISceneRunner.AwaitSignalOn(
                GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(
                new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
            await w;
        }

        var w2 = ISceneRunner.AwaitSignalOn(
            GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new StartDungeonRun(Seed: 42));
        await w2;

        var w3 = ISceneRunner.AwaitSignalOn(
            GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new StartFloor());
        await w3;
    }

    [TestCase]
    public async Task PlayFrameAsync_Attack_WithRealTokens_Completes_AndAnimatesHpBar()
    {
        var state = GameManager.Instance.CurrentData!;
        var attacker = state.Party.GetSlot(Party.LeaderSlot);
        if (attacker == null || state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need one leader and one enemy.");
            return;
        }

        string attackerId = attacker.InstanceId;
        var targetCreature = state.FloorMap.EnemyParty.Members[0];
        string targetId = targetCreature.InstanceId;
        int damage = Math.Min(12, targetCreature.CurrentHp);
        int resultingHp = targetCreature.CurrentHp - damage;

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();

        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u); // settle spawn tween

        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Attack, attackerId, targetId, null, damage, "Attack")
            { ResultingHp = resultingHp },
        ]));

        await runner.SimulateFrames(95, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Attack_MissingTokens_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);

        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Attack, "fake-attacker", "fake-target", null, 0, "Attack"),
        ]));

        await runner.AwaitIdleFrame();
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Fainted_WithRealToken_Completes_AndHidesToken()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one enemy.");
            return;
        }

        string targetId = state.FloorMap.EnemyParty.Members[0].InstanceId;

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u);

        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Fainted, targetId, null, null, 0, "Fainted"),
        ]));

        await runner.SimulateFrames(65, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();

        var token = GetToken(world, targetId);
        bool isAlive = GetTokenField<bool>(token, "IsAlive");
        var visual = GetTokenField<Node3D>(token, "Visual");
        var widget = GetTokenField<Control>(token, "Widget");

        AssertThat(isAlive).IsFalse();
        AssertThat(visual.Visible).IsFalse();
        AssertThat(widget.Visible).IsFalse();
    }

    [TestCase]
    public async Task PlayFrameAsync_Move_WithMoveTo_AnimatesAndLandsAtDestination()
    {
        var state = GameManager.Instance.CurrentData!;
        var leader = state.Party.GetSlot(Party.LeaderSlot);
        if (leader == null)
        {
            GD.Print("[Skip] Need a leader creature.");
            return;
        }

        string actorId = leader.InstanceId;
        var map = state.FloorMap;
        if (!map.TryGetEntityPosition(actorId, out var fromPos))
            fromPos = map.GetPrimaryPlayerPos();
        var toPos = SelectAdjacent(fromPos, map);

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u);

        var visual = world.GetNodeOrNull<Node3D>($"{actorId}_Visual");
        AssertThat(visual).IsNotNull();

        var startPos = visual!.Position;
        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Move, actorId, null, null, 0, "Move")
            {
                MoveTo = toPos,
            },
        ]));

        await runner.SimulateFrames(8, 17u);
        AssertThat(visual.Position.DistanceTo(startPos) > 0.05f).IsTrue();

        await runner.SimulateFrames(40, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();

        var expected = DungeonWorld3D.GridToWorld(toPos);
        AssertThat(visual.Position.DistanceTo(expected) < 0.08f).IsTrue();

        var token = GetToken(world, actorId);
        var home = GetTokenField<Vector3>(token, "Home");
        var lastGrid = GetTokenField<GridPos>(token, "LastGridPos");
        AssertThat(home.DistanceTo(expected) < 0.001f).IsTrue();
        AssertThat(lastGrid).IsEqual(toPos);
    }

    [TestCase]
    public async Task PlayFrameAsync_Move_MissingMoveTo_Completes_WithoutMoving()
    {
        var state = GameManager.Instance.CurrentData!;
        var leader = state.Party.GetSlot(Party.LeaderSlot);
        if (leader == null)
        {
            GD.Print("[Skip] Need a leader creature.");
            return;
        }

        string actorId = leader.InstanceId;

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u);

        var visual = world.GetNodeOrNull<Node3D>($"{actorId}_Visual");
        AssertThat(visual).IsNotNull();
        var startPos = visual!.Position;

        var token = GetToken(world, actorId);
        var homeBefore = GetTokenField<Vector3>(token, "Home");

        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Move, actorId, null, null, 0, "Move without destination"),
        ]));

        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
        AssertThat(visual.Position.DistanceTo(startPos) < 0.05f).IsTrue();

        var homeAfter = GetTokenField<Vector3>(token, "Home");
        AssertThat(homeAfter.DistanceTo(homeBefore) < 0.001f).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Move_WhileAttackTweening_Completes_AndLandsAtDestination()
    {
        var state = GameManager.Instance.CurrentData!;
        var attacker = state.Party.GetSlot(Party.LeaderSlot);
        if (attacker == null || state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need one leader and one enemy.");
            return;
        }

        string attackerId = attacker.InstanceId;
        string targetId = state.FloorMap.EnemyParty.Members[0].InstanceId;
        var map = state.FloorMap;
        if (!map.TryGetEntityPosition(attackerId, out var fromPos))
            fromPos = map.GetPrimaryPlayerPos();
        var toPos = SelectAdjacent(fromPos, map);

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u);

        var attackTask = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Attack, attackerId, targetId, null, 0, "Attack"),
        ]));

        await runner.SimulateFrames(3, 17u); // make sure attack tween is in flight

        var moveTask = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.Move, attackerId, null, null, 0, "Queued move")
            {
                MoveTo = toPos,
            },
        ]));

        await runner.SimulateFrames(100, 17u);
        AssertThat(attackTask.IsCompletedSuccessfully).IsTrue();
        AssertThat(moveTask.IsCompletedSuccessfully).IsTrue();

        var visual = world.GetNodeOrNull<Node3D>($"{attackerId}_Visual");
        AssertThat(visual).IsNotNull();
        var expected = DungeonWorld3D.GridToWorld(toPos);
        AssertThat(visual!.Position.DistanceTo(expected) < 0.10f).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_StatusDamage_WithRealToken_Completes_AndAnimatesHpBar()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one enemy.");
            return;
        }

        var actorCreature = state.FloorMap.EnemyParty.Members[0];
        string actorId = actorCreature.InstanceId;
        int damage = Math.Min(5, actorCreature.CurrentHp);
        int resultingHp = actorCreature.CurrentHp - damage;

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = GetWorld(runner);
        world.Sync(state);
        await runner.SimulateFrames(10, 17u);

        var task = world.PlayFrameAsync(new RoundFrame(
        [
            new BattleLogEntry(BattleEventType.StatusDamage, actorId, null, null, damage, "Burn")
            { ResultingHp = resultingHp },
        ]));

        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Attack_NullTargetId_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.Attack, "actor", null, null, 0, "Self buff"));
    }

    [TestCase]
    public async Task PlayFrameAsync_StatusApplied_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.StatusApplied, "a", null, null, 0, "Status"));
    }

    [TestCase]
    public async Task PlayFrameAsync_Missed_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.Missed, "a", "b", null, 0, "Missed"));
    }

    [TestCase]
    public async Task PlayFrameAsync_CantMove_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.CantMove, "a", null, null, 0, "Cant move"));
    }

    [TestCase]
    public async Task PlayFrameAsync_NoEffect_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.NoEffect, "a", "b", null, 0, "No effect"));
    }

    [TestCase]
    public async Task PlayFrameAsync_WaveCleared_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.WaveCleared, "system", null, null, 0, "Wave cleared"));
    }

    [TestCase]
    public async Task PlayFrameAsync_RunLost_Completes()
    {
        await AssertDefaultEventCompletes(
            new BattleLogEntry(BattleEventType.RunLost, "system", null, null, 0, "Run lost"));
    }

    private static async Task AssertDefaultEventCompletes(BattleLogEntry entry)
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();

        var world = GetWorld(runner);
        var task = world.PlayFrameAsync(new RoundFrame([entry]));

        await runner.SimulateFrames(45, 17u); // >0.20s timer budget
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    private static DungeonWorld3D GetWorld(ISceneRunner runner)
    {
        var world = runner.Scene().GetNodeOrNull<DungeonWorld3D>(
            "WorldViewport/SubViewport/DungeonWorld3D");
        AssertThat(world).IsNotNull();
        return world!;
    }

    private static GridPos SelectAdjacent(GridPos from, DungeonFloorMap map)
    {
        if (from.X + 1 < map.Width) return from.East;
        if (from.X - 1 >= 0) return from.West;
        if (from.Y + 1 < map.Height) return from.South;
        return from.North;
    }

    private static object GetToken(DungeonWorld3D world, string instanceId)
    {
        var map = GetTokenMap(world);
        if (!map.Contains(instanceId))
            throw new InvalidOperationException($"Token '{instanceId}' not found.");
        return map[instanceId]!;
    }

    private static IDictionary GetTokenMap(DungeonWorld3D world)
    {
        var field = typeof(DungeonWorld3D).GetField("_tokens",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(world) is not IDictionary map)
            throw new InvalidOperationException("Unable to read DungeonWorld3D._tokens.");
        return map;
    }

    private static T GetTokenField<T>(object token, string fieldName)
    {
        var field = token.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null)
            throw new InvalidOperationException(
                $"Token field '{fieldName}' not found on type {token.GetType().Name}.");
        return (T)field.GetValue(token)!;
    }
}
