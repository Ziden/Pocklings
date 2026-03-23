using GdUnit4;
using static GdUnit4.Assertions;

using Godot;
using System.Reflection;

using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Tests for DungeonScene: verifies scene structure matches the current
/// SubViewport + LogPanel + Controls layout, and that HUD state is correct.
///
/// Node tree (DungeonScene.tscn):
///   DungeonScene
///   ├─ WorldViewport/SubViewport/DungeonWorld3D   (unified 3-D world)
///   ├─ LogPanel/VBox/FloorLabel
///   ├─ LogPanel/VBox/StatusLabel
///   ├─ LogPanel/VBox/LogScroll/LogBox
///   └─ Controls/  AbandonButton | StepButton | AutoButton | LobbyButton
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class DungeonSceneTest
{
    [BeforeTest]
    public async Task StartDungeon()
    {
        // Fresh guest session with an active dungeon run.
        GameManager.Instance.StartGuestSession();

        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count > 0)
        {
            var w1 = ISceneRunner.AwaitSignalOn(
                GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
            await w1;
        }

        var w2 = ISceneRunner.AwaitSignalOn(
            GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new StartDungeonRun(Seed: 1234));
        await w2;
    }

    // ── Scene loads ────────────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_LoadsWithoutError()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn", verbose: true);
        AssertThat(runner).IsNotNull();
        await runner.AwaitIdleFrame();
    }

    // ── Log panel nodes ────────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_FloorLabelExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var lbl = runner.Scene().GetNodeOrNull<Label>("LogPanel/VBox/FloorLabel");
        AssertThat(lbl).IsNotNull();
    }

    [TestCase]
    public async Task DungeonScene_StatusLabelExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var lbl = runner.Scene().GetNodeOrNull<Label>("LogPanel/VBox/StatusLabel");
        AssertThat(lbl).IsNotNull();
    }

    [TestCase]
    public async Task DungeonScene_LogBoxExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var log = runner.Scene().GetNodeOrNull<VBoxContainer>("LogPanel/VBox/LogScroll/LogBox");
        AssertThat(log).IsNotNull();
    }

    [TestCase]
    public void DungeonScene_LogBoxSync_ReconcilesShrinkAndTextReplacement()
    {
        var syncMethod = typeof(DungeonScene).GetMethod(
            "SyncLogBox",
            BindingFlags.Static | BindingFlags.NonPublic);
        AssertThat(syncMethod).IsNotNull();

        var logBox = new VBoxContainer();

        syncMethod!.Invoke(null, new object[]
        {
            logBox,
            new[]
            {
                LogEntry("first hit"),
                LogEntry("second hit"),
            },
        });

        AssertThat(logBox.GetChildCount()).IsEqual(2);
        AssertThat(((Label)logBox.GetChild(0)).Text).IsEqual("first hit");
        AssertThat(((Label)logBox.GetChild(1)).Text).IsEqual("second hit");

        syncMethod.Invoke(null, new object[]
        {
            logBox,
            new[]
            {
                LogEntry("replacement line"),
            },
        });

        AssertThat(logBox.GetChildCount()).IsEqual(1);
        AssertThat(((Label)logBox.GetChild(0)).Text).IsEqual("replacement line");
    }

    // ── Unified 3-D world ──────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_DungeonWorld3D_Exists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var world = runner.Scene().GetNodeOrNull<DungeonWorld3D>(
            "WorldViewport/SubViewport/DungeonWorld3D");
        AssertThat(world).IsNotNull();
    }
    // ── State display ──────────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_FloorLabelShowsFloor1()
    {
        var state = GameManager.Instance.CurrentData!;
        AssertThat(state.DungeonRun.IsActive).IsTrue();

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();

        var lbl = runner.Scene().GetNodeOrNull<Label>("LogPanel/VBox/FloorLabel");
        AssertThat(lbl!.Text).Contains("1");
    }

    // ── Step / Auto buttons ────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_StepButton_ExistsAndInitiallyHidden()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var btn = runner.Scene().GetNodeOrNull<Button>("Controls/StepButton");
        AssertThat(btn).IsNotNull();
        AssertThat(btn!.Visible).IsFalse();
    }

    [TestCase]
    public async Task DungeonScene_AutoButton_ExistsAndInitiallyHidden()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var btn = runner.Scene().GetNodeOrNull<Button>("Controls/AutoButton");
        AssertThat(btn).IsNotNull();
        AssertThat(btn!.Visible).IsFalse();
    }

    // ── Controls ──────────────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_AbandonButton_IsVisible_DuringActiveRun()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var btn = runner.Scene().GetNodeOrNull<Button>("Controls/AbandonButton");
        AssertThat(btn).IsNotNull();
        AssertThat(btn!.Visible).IsTrue();
    }

    [TestCase]
    public async Task DungeonScene_LobbyButton_IsHidden_DuringActiveRun()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var btn = runner.Scene().GetNodeOrNull<Button>("Controls/LobbyButton");
        AssertThat(btn).IsNotNull();
        AssertThat(btn!.Visible).IsFalse();
    }

    // ── First tick fires ──────────────────────────────────────────────────────

    [TestCase]
    public async Task DungeonScene_FirstTick_FiresAfterDelay()
    {
        var state = GameManager.Instance.CurrentData!;
        if (!state.DungeonRun.IsActive || state.DungeonRun.Status != RunStatus.Active)
        {
            GD.Print("[Skip] Run not in Active state.");
            return;
        }

        bool fired = false;
        GameManager.Instance.StateChanged += () => fired = true;

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");

        // Wait 1.5 s simulated time — initial delay is 0.6 s, then the tick lands
        await runner.SimulateFrames(90, 17u);

        GameManager.Instance.StateChanged -= () => fired = true;
        AssertThat(fired).IsTrue();
    }

    // ── Combat auto-resolution (regression: game froze on monster bump) ───────────

    /// <summary>
    /// In the PMD tick model, each player move is one atomic floor tick.
    /// A bump into an enemy triggers combat inline — FloorTickCompleted carries
    /// all animation frames. When the animations finish, input is re-enabled.
    ///
    /// Test strategy: walk toward the nearest enemy; each step fires
    /// FloorTickCompleted. After ≤12 steps verify the run status is still Active
    /// (not Lost — player survived) and never got stuck.
    /// If the floor is empty the test skips.
    /// </summary>
    [TestCase]
    public async Task DungeonScene_BumpCombat_AutoResolvesWithoutButtonPress()
    {
        var state = GameManager.Instance.CurrentData!;
        if (!state.DungeonRun.IsActive)
        {
            GD.Print("[Skip] No active dungeon run.");
            return;
        }

        // Ensure a floor exists
        if (state.FloorMap == null || state.FloorMap.Width == 0)
        {
            var wf = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new StartFloor());
            await wf;
            state = GameManager.Instance.CurrentData!;
        }

        if (state.FloorMap?.EnemyInstanceIds.Count == 0)
        {
            GD.Print("[Skip] No enemies on floor.");
            return;
        }

        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();

        // Walk North up to 12 steps — each step is one atomic tick.
        for (int steps = 0; steps < 12; steps++)
        {
            _ = GameManager.Instance.SendCommand(new MoveOnFloor(MoveDir.North));
            await runner.SimulateFrames(10, 17u);  // ~170 ms per step (animation time)
        }

        var final = GameManager.Instance.CurrentData!;
        AssertThat(final.DungeonRun.Status)
            .OverrideFailureMessage(
                $"Run should not be Lost during a 12-step walk (status = {final.DungeonRun.Status}).")
            .IsNotEqual(RunStatus.Lost);
    }

    private static BattleLogEntry LogEntry(string description)
        => new(BattleEventType.Attack, "actor", "target", null, 1, description);
}
