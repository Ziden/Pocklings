using GdUnit4;
using static GdUnit4.Assertions;

using Godot;

using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Tests for the reworked GridAssignmentScene.
///
/// Grid layout: 4 columns per row.
///   Row 0 (leader):    label(0) | slot-0(1) | spacer(2) | spacer(3)
///   Row 1 (followers): label(4) | slot-1(5) | slot-2(6) | slot-3(7)
/// Child index formula: slot 0 → 1; slots 1-3 → slot + 4
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class GridAssignmentSceneTest
{
    [BeforeTest]
    public void EnsureGuestSession() => GameManager.Instance.StartGuestSession();

    // Helper: child index in the 4-col GridContainer for a logical slot index 0-3.
    private static int GridIndexForSlot(int slot) => slot == 0 ? 1 : slot + 4;

    private static GridContainer  GetGrid(Node scene)    => scene.GetNode<GridContainer>("VBox/HBox/GridPanel/GridContainer");
    private static VBoxContainer  GetRoster(Node scene)  => scene.GetNode<VBoxContainer>("VBox/HBox/RosterPanel/RosterScroll/RosterContainer");
    private static Label          GetSelLabel(Node scene) => scene.GetNode<Label>("VBox/SelectedLabel");

    // â”€â”€ Scene structure â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_LoadsWithoutError()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn", verbose: true);
        AssertThat(runner).IsNotNull();
        await runner.AwaitIdleFrame();
    }

    [TestCase]
    public async Task GridAssignment_SelectedLabelExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        AssertThat(runner.Scene().GetNodeOrNull<Label>("VBox/SelectedLabel")).IsNotNull();
    }

    [TestCase]
    public async Task GridAssignment_GridContainerExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        AssertThat(runner.Scene().GetNodeOrNull<GridContainer>("VBox/HBox/GridPanel/GridContainer")).IsNotNull();
    }

    [TestCase]
    public async Task GridAssignment_RosterContainerExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        AssertThat(runner.Scene().GetNodeOrNull<VBoxContainer>("VBox/HBox/RosterPanel/RosterScroll/RosterContainer")).IsNotNull();
    }

    [TestCase]
    public async Task GridAssignment_FooterButtonsExist()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        AssertThat(runner.Scene().GetNodeOrNull<Button>("VBox/Footer/BackButton")).IsNotNull();
        AssertThat(runner.Scene().GetNodeOrNull<Button>("VBox/Footer/ClearButton")).IsNotNull();
    }

    // â”€â”€ Grid panel layout â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_GridHas8Children_4ColsBy2Rows()
    {
        // Row 0 (leader): label + slot + 2 spacers = 4
        // Row 1 (followers): label + 3 slots = 4  → total 8
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        AssertThat(GetGrid(runner.Scene()).GetChildCount()).IsEqual(8);
    }

    [TestCase]
    public async Task GridAssignment_RowLabels_Are_Disabled()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        var grid = GetGrid(runner.Scene());
        // First child of each row (indices 0, 4) must be a disabled Button (row label)
        foreach (int labelIdx in new[] { 0, 4 })
        {
            var lbl = grid.GetChild<Button>(labelIdx);
            AssertThat(lbl.Disabled).IsTrue();
        }
    }

    [TestCase]
    public async Task GridAssignment_RowLabels_ShowLeaderAndFollowers()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        var grid = GetGrid(runner.Scene());
        AssertThat(grid.GetChild<Button>(0).Text).IsEqual("LEADER");
        AssertThat(grid.GetChild<Button>(4).Text).IsEqual("FOLLOWERS");
    }

    [TestCase]
    public async Task GridAssignment_EmptySlotButton_ShowsEmpty()
    {
        // Eject slot 0 so it is definitely empty
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var w = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await w;
        }

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        var btn = GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0));
        AssertThat(btn.Text).Contains("empty");
    }

    // â”€â”€ BUG REPRO + FIX: grid must show Nickname, not raw SpeciesId â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_OccupiedSlot_ShowsNickname_NotSpeciesId()
    {
        // Ensure slot 0 is occupied
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var creature = state.Roster.Creatures[0];
        if (state.Party.GetSlot(0) == null)
        {
            var w = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, creature.InstanceId));
            await w;
        }

        state = GameManager.Instance.CurrentData!;
        var placed = state.Party.GetSlot(0);
        if (placed == null) return;

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        var btn = GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0));

        // Nickname is the display name e.g. "Charmander"; SpeciesId is "charmander".
        // Before the fix the button showed the lowercase internal id.
        AssertThat(btn.Text).Contains(placed.Nickname);
        // Regression guard: the raw lowercase id should NOT appear alone as the name.
        // (It can appear as a substring if Nickname happens to equal it, but that
        //  would mean the catalog has a bug too â€” safe to assert Nickname is present.)
        AssertThat(btn.Text).IsNotEqual(placed.SpeciesId);
    }

    [TestCase]
    public async Task GridAssignment_RosterButton_ShowsNickname_NotSpeciesId()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var creature = state.Roster.Creatures[0];

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        var btn = GetRoster(runner.Scene()).GetChild<Button>(0);
        AssertThat(btn.Text).Contains(creature.Nickname);
        AssertThat(btn.Text).IsNotEqual(creature.SpeciesId);
    }

    // â”€â”€ SelectedLabel state updates â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_SelectedLabel_InitialText_IsInstruction()
    {
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        var lbl = GetSelLabel(runner.Scene());
        // Must contain an instruction keyword, not an error
        AssertThat(lbl.Text.ToLowerInvariant()).Contains("tap");
    }

    [TestCase]
    public async Task GridAssignment_SelectedLabel_UpdatesOnRosterClick()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var creature = state.Roster.Creatures[0];

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        var lbl = GetSelLabel(runner.Scene());
        AssertThat(lbl.Text).Contains(creature.Nickname);
        AssertThat(lbl.Text.ToLowerInvariant()).Contains("slot");
    }

    [TestCase]
    public async Task GridAssignment_SelectedLabel_UpdatesOnGridSlotClick()
    {
        // Ensure slot 0 is empty so clicking it sets pendingGridSlot
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var w = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await w;
        }

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        var lbl = GetSelLabel(runner.Scene());
        AssertThat(lbl.Text.ToLowerInvariant()).Contains("leader");
        AssertThat(lbl.Text.ToLowerInvariant()).Contains("roster");
    }

    // â”€â”€ Clear button â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_ClearButton_ResetsSelectionState()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        // Select a roster creature
        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // Label should now mention the creature name
        AssertThat(GetSelLabel(runner.Scene()).Text.ToLowerInvariant()).Contains("selected");

        // Press Clear
        runner.Scene().GetNode<Button>("VBox/Footer/ClearButton").EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // Label should be back to instruction text
        AssertThat(GetSelLabel(runner.Scene()).Text.ToLowerInvariant()).Contains("tap");
    }

    // â”€â”€ Click interaction: roster-first flow â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_RosterFirst_ThenGridSlot_AssignsCreature()
    {
        // Ensure slot 0 is empty
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var ew = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await ew;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        // Step 1: tap first roster button
        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // Step 2: tap grid slot 0
        bool changed = false;
        GameManager.Instance.StateChanged += () => changed = true;
        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.SimulateFrames(3);

        AssertThat(changed).IsTrue();
        AssertThat(GameManager.Instance.CurrentData!.Party.GetSlot(0)).IsNotNull();
    }

    // â”€â”€ Click interaction: grid-first flow â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_GridSlotFirst_ThenRosterCreature_AssignsCreature()
    {
        // Ensure slot 0 is empty
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var ew = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await ew;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        // Step 1: tap empty grid slot 0 first
        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // SelectedLabel should mention slot
        AssertThat(GetSelLabel(runner.Scene()).Text.ToLowerInvariant()).Contains("leader");

        // Step 2: tap first roster button
        bool changed = false;
        GameManager.Instance.StateChanged += () => changed = true;
        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.SimulateFrames(3);

        AssertThat(changed).IsTrue();
        AssertThat(GameManager.Instance.CurrentData!.Party.GetSlot(0)).IsNotNull();
    }

    // â”€â”€ Click interaction: eject â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_ClickOccupiedSlot_EjectsCreature()
    {
        // Ensure slot 0 is occupied
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count > 0 && state.Party.GetSlot(0) == null)
        {
            var sw = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
            await sw;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) == null) return;

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        bool changed = false;
        GameManager.Instance.StateChanged += () => changed = true;

        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.SimulateFrames(3);

        AssertThat(changed).IsTrue();
        AssertThat(GameManager.Instance.CurrentData!.Party.GetSlot(0)).IsNull();
    }

    // â”€â”€ After-assignment grid update â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [TestCase]
    public async Task GridAssignment_AfterAssign_GridButtonShowsNickname()
    {
        // Put a known creature in slot 0 via command
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var ew = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await ew;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var target   = state.Roster.Creatures[0];
        var waiter   = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, target.InstanceId));
        await waiter;

        // Load scene AFTER state change so Refresh() sees the updated state
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        var btn = GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0));
        AssertThat(btn.Text).Contains(target.Nickname);
    }

    // â”€â”€ Immediate visual feedback (repro for "needs second tap" bug) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    /// <summary>
    /// Repro: in guest mode, GameManager.SendCommand is async-void and emits
    /// StateChanged only on the next frame (Godot sync context).  Without the
    /// CommitAssignment immediate rebuild, the grid button still shows "empty"
    /// after the first tap â€” the user sees no change and taps again.
    ///
    /// Fix: GridAssignmentScene.CommitAssignment rebuilds from LocalState
    /// (prediction applied synchronously) before the async continuation runs.
    /// The grid must show the nickname on the SAME idle frame as the tap.
    /// </summary>
    [TestCase]
    public async Task GridAssignment_RosterFirstFlow_GridUpdatesOnSameFrame_WithoutWaitingForStateChanged()
    {
        // Ensure slot 0 is empty, roster has a creature
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var ew = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await ew;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var target = state.Roster.Creatures[0];

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        // Step 1: tap roster creature (green highlight, selection recorded)
        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // Step 2: tap grid slot 0 â€” this should trigger CommitAssignment which
        // rebuilds the grid from LocalState IMMEDIATELY (same idle frame).
        // Do NOT await StateChanged â€” that's the whole point of the fix.
        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();  // one frame only â€” no SimulateFrames / signal wait

        var btn = GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0));
        // Grid button must already show the nickname â€” no second tap required.
        AssertThat(btn.Text)
            .OverrideFailureMessage(
                $"Grid slot 0 still shows '{btn.Text}' â€” expected '{target.Nickname}'.\n" +
                "This is the 'needs second tap' bug: CommitAssignment must rebuild from " +
                "LocalState synchronously rather than waiting for async StateChanged.")
            .Contains(target.Nickname);
    }

    [TestCase]
    public async Task GridAssignment_GridFirstFlow_GridUpdatesOnSameFrame_WithoutWaitingForStateChanged()
    {
        // Ensure slot 0 is empty, roster has a creature
        var state = GameManager.Instance.CurrentData!;
        if (state.Party.GetSlot(0) != null)
        {
            var ew = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
            await ew;
        }
        state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var target = state.Roster.Creatures[0];

        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();

        // Step 1: tap empty grid slot first (yellow highlight)
        GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0)).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        // Label should show slot is selected
        AssertThat(GetSelLabel(runner.Scene()).Text.ToLowerInvariant()).Contains("leader");

        // Step 2: tap roster creature â€” should trigger CommitAssignment immediately
        GetRoster(runner.Scene()).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();  // one frame only

        var btn = GetGrid(runner.Scene()).GetChild<Button>(GridIndexForSlot(0));
        AssertThat(btn.Text)
            .OverrideFailureMessage(
                $"Grid slot 0 still shows '{btn.Text}' â€” expected '{target.Nickname}'.\n" +
                "Grid-first flow also suffers from the 'needs second tap' bug.")
            .Contains(target.Nickname);
    }
}