using GdUnit4;
using static GdUnit4.Assertions;

using Godot;
using System.Linq;
using System.Collections.Generic;

using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Tests for <see cref="BattleArena3D"/>.
///
/// Covers:
///   • Scene structure — Camera3D and DirectionalLight3D present after _Ready
///   • Sync — correct number of MeshInstance3D tokens spawned; player on Z &lt; 0,
///     enemy on Z &gt; 0
///   • PlayFrameAsync — returned Task always completes for Attack, Fainted, and
///     non-animated events, including when tokens are missing (graceful path)
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class BattleArena3DTest
{
    // ── Test setup ─────────────────────────────────────────────────────────────
    // Every test gets a fresh guest session with one creature in slot 0 and an
    // active dungeon run so GameManager.Instance.CurrentState is non-null.

    [BeforeTest]
    public async Task SetupDungeonRun()
    {
        GameManager.Instance.StartGuestSession();

        var state = GameManager.Instance.CurrentState!;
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

    // ── Scene structure ────────────────────────────────────────────────────────

    [TestCase]
    public async Task BattleArena3D_Loads_WithoutError()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn", verbose: true);
        AssertThat(runner).IsNotNull();
        await runner.AwaitIdleFrame();
    }

    [TestCase]
    public async Task BattleArena3D_HasCamera3D()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var cam = runner.Scene().GetNodeOrNull<Camera3D>("Camera3D");
        AssertThat(cam).IsNotNull();
    }

    [TestCase]
    public async Task BattleArena3D_HasDirectionalLight()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var light = runner.Scene().GetNodeOrNull<DirectionalLight3D>("SunLight");
        AssertThat(light).IsNotNull();
    }

    // ── Sync ──────────────────────────────────────────────────────────────────

    [TestCase]
    public async Task Sync_WithActiveRun_SpawnsPlayerAndEnemyTokens()
    {
        var state = GameManager.Instance.CurrentState!;
        int playerCount = 0;
        for (int i = 0; i < Party.TotalSlots; i++)
            if (state.Party.GetSlot(i) != null) playerCount++;
        int enemyCount = state.FloorMap.EnemyParty.Members.Count;

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        // Each token is a MeshInstance3D added directly to the arena root.
        // The floor is a StaticBody3D child, so it is not counted here.
        int tokenCount = runner.Scene()
            .GetChildren()
            .OfType<MeshInstance3D>()
            .Count();

        AssertThat(tokenCount).IsEqual(playerCount + enemyCount);
    }

    [TestCase]
    public async Task Sync_PlayerTokens_AreOnNegativeSideZ()
    {
        var state = GameManager.Instance.CurrentState!;

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        // Player slot 0 maps to Z = PlayerFrontZ = -1.5 (negative side)
        var tokens = arena.GetChildren().OfType<MeshInstance3D>().ToList();

        // At least one player token should be on the negative-Z half
        bool anyPlayerSide = tokens.Any(t => t.Position.Z < 0f);
        AssertThat(anyPlayerSide).IsTrue();
    }

    [TestCase]
    public async Task Sync_EnemyTokens_AreOnPositiveSideZ()
    {
        var state = GameManager.Instance.CurrentState!;

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        // Enemy slot 0 maps to Z = EnemyFrontZ = +1.5 (positive side)
        var tokens = arena.GetChildren().OfType<MeshInstance3D>().ToList();

        bool anyEnemySide = tokens.Any(t => t.Position.Z > 0f);
        AssertThat(anyEnemySide).IsTrue();
    }

    [TestCase]
    public async Task Sync_CalledTwice_DoesNotDuplicateTokens()
    {
        var state = GameManager.Instance.CurrentState!;

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        int firstCount = arena.GetChildren().OfType<MeshInstance3D>().Count();

        arena.Sync(state); // second sync with same state
        await runner.AwaitIdleFrame();

        int secondCount = arena.GetChildren().OfType<MeshInstance3D>().Count();

        AssertThat(secondCount).IsEqual(firstCount);
    }

    // ── PlayFrameAsync — graceful (missing tokens) ────────────────────────────
    // Even when the attacker / target ID is not in the token map, the Task must
    // complete so animation never gets silently stuck.

    [TestCase]
    public async Task PlayFrameAsync_Attack_MissingTokens_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena  = (BattleArena3D)runner.Scene();
        var entry  = new BattleLogEntry(
            EventType:   BattleEventType.Attack,
            ActorId:     "fake-attacker",
            TargetId:    "fake-target",
            MoveId:      null,
            Damage:      0,
            Description: "Test attack"
        );

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        // No tokens → both missing branches hit immediately → completes in < 1 frame
        await runner.AwaitIdleFrame();
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Fainted_MissingToken_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        var entry = new BattleLogEntry(
            EventType:   BattleEventType.Fainted,
            ActorId:     "fake-id",
            TargetId:    null,
            MoveId:      null,
            Damage:      0,
            Description: "Fainted"
        );

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        await runner.AwaitIdleFrame();
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_DefaultEvent_Completes_Within1Second()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        var entry = new BattleLogEntry(
            EventType:   BattleEventType.StatusApplied,  // non-animated event
            ActorId:     "fake-id",
            TargetId:    null,
            MoveId:      null,
            Damage:      0,
            Description: "Status applied"
        );

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        // Default timer is 0.20 s — simulate 45 frames @ 17 ms ≈ 0.77 s
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    // ── PlayFrameAsync — real tokens ───────────────────────────────────────────

    [TestCase]
    public async Task PlayFrameAsync_Attack_WithRealTokens_Completes()
    {
        var state = GameManager.Instance.CurrentState!;

        // Need at least one player creature and one enemy
        if (state.Party.GetSlot(0) == null || state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one ally and one enemy.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena      = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        string attackerId = state.Party.GetSlot(0)!.InstanceId;
        string targetId   = state.FloorMap.EnemyParty.Members[0].InstanceId;

        var entry = new BattleLogEntry(
            EventType:   BattleEventType.Attack,
            ActorId:     attackerId,
            TargetId:    targetId,
            MoveId:      null,
            Damage:      15,
            Description: "Test attack"
        );

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        // Lunge + shake are concurrent (~0.40 s total). Simulate 90 frames @ 17 ms ≈ 1.53 s.
        await runner.SimulateFrames(90, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Fainted_WithRealToken_Completes()
    {
        var state = GameManager.Instance.CurrentState!;

        if (state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one enemy.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        string targetId = state.FloorMap.EnemyParty.Members[0].InstanceId;
        var entry = new BattleLogEntry(
            EventType:   BattleEventType.Fainted,
            ActorId:     targetId,
            TargetId:    null,
            MoveId:      null,
            Damage:      0,
            Description: "Enemy fainted"
        );

        bool done = false;
        var task = arena.PlayFrameAsync(new RoundFrame([entry]));
        task.ContinueWith(_ => done = true);

        // Faint tween is 0.25 s — simulate 60 frames @ 17 ms ≈ 1.0 s
        await runner.SimulateFrames(60, 17u);
        AssertThat(done).IsTrue();
    }

    // Regression: Attack with MoveId spawns type particles (SpawnTypeParticles).
    // Before fix: tweened "modulate:a" on MeshInstance3D (not a valid property) →
    // Godot error + exception → animation stuck.
    [TestCase]
    public async Task PlayFrameAsync_Attack_WithMoveId_SpawnsParticles_AndCompletes()
    {
        var state = GameManager.Instance.CurrentState!;
        if (state.Party.GetSlot(0) == null || state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one ally and one enemy.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        string attackerId = state.Party.GetSlot(0)!.InstanceId;
        string targetId   = state.FloorMap.EnemyParty.Members[0].InstanceId;

        // "tackle" is always in the catalog — triggers SpawnTypeParticles
        var entry = new BattleLogEntry(BattleEventType.Attack, attackerId, targetId, "tackle", 20, "Tackle");

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        await runner.SimulateFrames(90, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    // ── Regression: Sync mid-animation ───────────────────────────────────────
    // Root cause: LungeToken / ShakeToken store tok.Mesh in the tween callback
    // closure. If Sync() is called while the tween is in flight (e.g. a new
    // state arrives from OnStateChanged), it calls tok.Mesh.QueueFree(). When
    // the tween fires its final TweenCallback, accessing the freed mesh throws
    // and the TaskCompletionSource never completes — leaving PlayFrameAsync stuck.

    [TestCase]
    public async Task PlayFrameAsync_Attack_SyncCalledMidAnimation_Completes()
    {
        var stateWithCreatures = GameManager.Instance.CurrentState!;
        if (stateWithCreatures.Party.GetSlot(0) == null
            || stateWithCreatures.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one ally and one enemy.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(stateWithCreatures);
        await runner.AwaitIdleFrame();

        string attackerId = stateWithCreatures.Party.GetSlot(0)!.InstanceId;
        string targetId   = stateWithCreatures.FloorMap.EnemyParty.Members[0].InstanceId;

        var task = arena.PlayFrameAsync(new RoundFrame(
            [new BattleLogEntry(BattleEventType.Attack, attackerId, targetId, null, 10, "Attack")]));

        // Tween is now in-flight. Sync() frees the meshes mid-animation.
        await runner.AwaitIdleFrame();
        GameManager.Instance.StartGuestSession();
        arena.Sync(GameManager.Instance.CurrentState!);  // meshes freed here
        await runner.AwaitIdleFrame();

        // Give the tweens time to fire their callbacks (1.0 s of animation)
        await runner.SimulateFrames(90, 17u);

        // Without the fix this fails: callback throws on freed mesh, TCS never set
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Fainted_SyncCalledMidAnimation_Completes()
    {
        var state = GameManager.Instance.CurrentState!;
        if (state.FloorMap.EnemyParty.Members.Count == 0)
        {
            GD.Print("[Skip] Need at least one enemy.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.AwaitIdleFrame();

        string targetId = state.FloorMap.EnemyParty.Members[0].InstanceId;

        var task = arena.PlayFrameAsync(new RoundFrame(
            [new BattleLogEntry(BattleEventType.Fainted, targetId, null, null, 0, "Fainted")]));

        await runner.AwaitIdleFrame();
        GameManager.Instance.StartGuestSession();
        arena.Sync(GameManager.Instance.CurrentState!);  // mesh freed mid-tween
        await runner.AwaitIdleFrame();

        await runner.SimulateFrames(60, 17u);

        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    // Covers every event type that hits the default 0.20-s timer.
    // If ANY of these fail, PlayFrameAsync will not complete for that event type
    // and the battle will stall.  If you add a new PlayEvent switch case, add
    // a corresponding test here.

    [TestCase]
    public async Task PlayFrameAsync_Attack_NullTargetId_Completes()
    {
        // Attack with no target (e.g. self-buff) misses the 'when' guard.
        // Should drop to the default 0.20-s timer — NOT get stuck.
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        var entry = new BattleLogEntry(BattleEventType.Attack, "actor", null, null, 0, "Self buff");

        var task = arena.PlayFrameAsync(new RoundFrame([entry]));

        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Move_WithRealToken_AnimatesDisplacement_AndCompletes()
    {
        var state = GameManager.Instance.CurrentState!;
        var actor = state.Party.GetSlot(0);
        if (actor == null)
        {
            GD.Print("[Skip] Need at least one allied creature in slot 0.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();

        var arena = (BattleArena3D)runner.Scene();
        arena.Sync(state);
        await runner.SimulateFrames(12, 17u); // allow spawn-pop to settle

        var visual = arena.GetNodeOrNull<Node3D>($"{actor.InstanceId}_Visual");
        AssertThat(visual).IsNotNull();

        var startPos = visual!.Position;
        var task = arena.PlayFrameAsync(new RoundFrame(
            [new BattleLogEntry(BattleEventType.Move, actor.InstanceId, null, null, 0, "Reposition")]));

        await runner.SimulateFrames(5, 17u);
        var midPos = visual.Position;
        AssertThat(midPos.DistanceTo(startPos) > 0.05f).IsTrue();

        await runner.SimulateFrames(40, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();

        var endPos = visual.Position;
        AssertThat(endPos.DistanceTo(startPos) < 0.05f).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_Missed_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.Missed, "a", "b", null, 0, "Missed")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_CantMove_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.CantMove, "a", null, null, 0, "Paralysed")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_NoEffect_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.NoEffect, "a", "b", null, 0, "No effect")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_StatusDamage_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.StatusDamage, "a", null, null, 5, "Burn")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_WaveCleared_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.WaveCleared, "a", null, null, 0, "Wave!")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }

    [TestCase]
    public async Task PlayFrameAsync_RunLost_Completes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Battle/BattleArena3D.tscn");
        await runner.AwaitIdleFrame();
        var arena = (BattleArena3D)runner.Scene();
        var task = arena.PlayFrameAsync(new RoundFrame([new BattleLogEntry(BattleEventType.RunLost, "a", null, null, 0, "Lost")]));
        await runner.SimulateFrames(45, 17u);
        AssertThat(task.IsCompletedSuccessfully).IsTrue();
    }
}
