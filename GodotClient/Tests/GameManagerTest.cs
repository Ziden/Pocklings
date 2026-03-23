using GdUnit4;
using static GdUnit4.Assertions;

using Godot;

using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Unit tests for the GameManager autoload singleton.
/// These run inside the Godot runtime, so GameManager.Instance is available.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class GameManagerTest
{
    [BeforeTest]
    public void ResetGuestSession()
    {
        GameManager.Instance.StartGuestSession();
    }

    // -- StartGuestSession ------------------------------------------------------

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_CurrentDataIsNotNull()
    {
        AssertThat(GameManager.Instance.CurrentData).IsNotNull();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_PlayerGoldIsZero()
    {
        var state = GameManager.Instance.CurrentData!;
        AssertThat(state.Player.Gold).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_DungeonRunIsInactive()
    {
        AssertThat(GameManager.Instance.CurrentData!.DungeonRun.IsActive).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_PartyHasFourSlots()
    {
        AssertThat(Party.TotalSlots).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_RosterHasCreatures()
    {
        AssertThat(GameManager.Instance.CurrentData!.Roster.Creatures.Count).IsGreaterEqual(3);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void StartGuestSession_IsLoadingIsFalse()
    {
        AssertThat(GameManager.Instance.IsLoading).IsFalse();
    }

    // -- StateChanged signal ----------------------------------------------------

    [TestCase]
    [RequireGodotRuntime]
    public async Task StartGuestSession_EmitsStateChangedSignal()
    {
        var signalWait = ISceneRunner.AwaitSignalOn(
            GameManager.Instance, GameManager.SignalName.StateChanged);
        GameManager.Instance.StartGuestSession();
        await signalWait;
    }

    // -- HealParty command ------------------------------------------------------

    [TestCase]
    [RequireGodotRuntime]
    public async Task SendCommand_HealParty_EmitsStateChanged()
    {
        var signalWait = ISceneRunner.AwaitSignalOn(
            GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new HealParty());
        await signalWait;
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task SendCommand_HealParty_CreaturesAtFullHp()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count > 0)
        {
            var w1 = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
            await w1;
        }

        var w2 = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new HealParty());
        await w2;

        var after = GameManager.Instance.CurrentData!;
        for (int i = 0; i < Party.TotalSlots; i++)
        {
            var c = after.Party.GetSlot(i);
            if (c != null)
                AssertThat(c.CurrentHp).IsEqual(c.MaxHp);
        }
    }

    // -- AssignGridSlot command -------------------------------------------------

    [TestCase]
    [RequireGodotRuntime]
    public async Task SendCommand_AssignGridSlot_MovesCreatureFromRosterToGrid()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var creature = state.Roster.Creatures[0];
        var w = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, creature.InstanceId));
        await w;

        var after = GameManager.Instance.CurrentData!;
        AssertThat(after.Party.GetSlot(0)).IsNotNull();
        AssertThat(after.Party.GetSlot(0)!.InstanceId).IsEqual(creature.InstanceId);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task SendCommand_AssignGridSlot_Null_EjectsCreatureToRoster()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count == 0) return;

        var w1 = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
        await w1;

        var w2 = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, null));
        await w2;

        AssertThat(GameManager.Instance.CurrentData!.Party.GetSlot(0)).IsNull();
    }

    // -- StartDungeonRun command ------------------------------------------------

    [TestCase]
    [RequireGodotRuntime]
    public async Task SendCommand_StartDungeonRun_ActivatesRun()
    {
        var state = GameManager.Instance.CurrentData!;
        if (state.Roster.Creatures.Count > 0)
        {
            var w = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
            _ = GameManager.Instance.SendCommand(new AssignGridSlot(0, state.Roster.Creatures[0].InstanceId));
            await w;
        }

        var runWait = ISceneRunner.AwaitSignalOn(GameManager.Instance, GameManager.SignalName.StateChanged);
        _ = GameManager.Instance.SendCommand(new StartDungeonRun(Seed: 42));
        await runWait;

        AssertThat(GameManager.Instance.CurrentData!.DungeonRun.IsActive).IsTrue();
    }
}
