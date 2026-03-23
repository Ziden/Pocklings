using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

public class CommandTests
{
    private static GameData FreshState(string accountId = "player1")
        => GameData.CreateNew(accountId);

    // ── StartDungeonRun ─────────────────────────────────────────────────────

    [Fact]
    public void StartDungeonRun_SetsRunAsActive()
    {
        var state  = FreshState();
        var result = new StartDungeonRun(Seed: 42).Execute(state).Data;

        Assert.True(result.DungeonRun.IsActive);
        Assert.Equal(RunStatus.Active, result.DungeonRun.Status);
        Assert.Equal(1, result.DungeonRun.CurrentFloor);
    }

    [Fact]
    public void StartFloor_GeneratesEnemyParty()
    {
        var state = new StartDungeonRun(Seed: 42).Execute(FreshState()).Data;
        var result = new StartFloor().Execute(state).Data;

        Assert.NotEmpty(result.FloorMap.EnemyParty.Members);
    }

    [Fact]
    public void StartDungeonRun_ThrowsIfRunAlreadyActive()
    {
        var state = new StartDungeonRun(Seed: 1).Execute(FreshState()).Data;

        Assert.Throws<InvalidOperationException>(() =>
            new StartDungeonRun(Seed: 2).Execute(state));
    }

    [Fact]
    public void StartDungeonRun_SameSeeds_ProduceSameEnemies()
    {
        var s1 = new StartFloor().Execute(new StartDungeonRun(Seed: 777).Execute(FreshState()).Data).Data;
        var s2 = new StartFloor().Execute(new StartDungeonRun(Seed: 777).Execute(FreshState()).Data).Data;
        var r1 = s1.FloorMap.EnemyParty;
        var r2 = s2.FloorMap.EnemyParty;

        Assert.Equal(r1.Members.Count, r2.Members.Count);
        Assert.Equal(r1.Members[0].SpeciesId, r2.Members[0].SpeciesId);
    }

    // ── MoveOnFloor / combat ──────────────────────────────────────────────────────

    /// <summary>Active run with an enemy placed directly North of the player (distance 1).</summary>
    private static (GameData State, string EnemyId) StateWithAdjacentEnemy()
    {
        var state    = new StartFloor().Execute(new StartDungeonRun(Seed: 1).Execute(FreshState()).Data).Data;
        var map      = state.FloorMap;
        var leaderId = state.Party.Members[0].InstanceId;
        var enemyId  = map.EnemyInstanceIds[0];

        // Move leader to be directly South of the first enemy
        var enemyPos     = map.EntityPositions[enemyId];
        var leaderNewPos = new GridPos(enemyPos.X, enemyPos.Y + 1);
        var positions    = new System.Collections.Generic.Dictionary<string, GridPos>(map.EntityPositions)
        {
            [leaderId] = leaderNewPos,
        };
        return (state.With(map with { EntityPositions = positions }), enemyId);
    }

    [Fact]
    public void MoveOnFloor_BumpEnemy_AdvancesRngCounter()
    {
        var (state, _) = StateWithAdjacentEnemy();
        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.True(result.DungeonRun.RngCounter > state.DungeonRun.RngCounter);
    }

    [Fact]
    public void MoveOnFloor_BumpEnemy_PopulatesLastRoundLog()
    {
        var (state, _) = StateWithAdjacentEnemy();
        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.NotEmpty(result.FloorMap.LastRoundLog);
    }

    [Fact]
    public void MoveOnFloor_WhenWeakEnemyDies_RemovedFromFloor()
    {
        var (state, enemyId) = StateWithAdjacentEnemy();
        var weakEnemy = state.FloorMap.EnemyParty.Members[0] with { CurrentHp = 1 };
        state = state.With(state.FloorMap with { EnemyParty = Party.FromMembers(new[] { weakEnemy }) });

        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.DoesNotContain(result.FloorMap.EnemyInstanceIds, id => id == enemyId);
    }

    [Fact]
    public void MoveOnFloor_WhenPlayerDies_StatusBecomesLost()
    {
        var (state, enemyId) = StateWithAdjacentEnemy();
        var dyingLeader = state.Party.Members[0] with { CurrentHp = 1 };
        // Must keep original InstanceId so MoveOnFloor finds it in EnemyInstanceIds
        var killer = StarterFactory.CreateCreature("voidscrawl", instanceIndex: 0)
            with { InstanceId = enemyId };

        state = state
            .With(Party.FromMembers(new[] { dyingLeader }))
            .With(state.FloorMap with { EnemyParty = Party.FromMembers(new[] { killer }) });

        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.Equal(RunStatus.Lost, result.DungeonRun.Status);
    }

    // ── AdvanceFloor ────────────────────────────────────────────────────────

    [Fact]
    public void AdvanceFloor_IncrementsFloor()
    {
        var state = BuildWonState();
        var result = new AdvanceFloor().Execute(state).Data;

        Assert.Equal(2, result.DungeonRun.CurrentFloor);
    }

    [Fact]
    public void AdvanceFloor_AwardsGold()
    {
        var state  = BuildWonState();
        var result = new AdvanceFloor().Execute(state).Data;

        Assert.True(result.Player.Gold > state.Player.Gold);
    }

    [Fact]
    public void AdvanceFloor_ThrowsIfRunNotWon()
    {
        var state = new StartDungeonRun(Seed: 1).Execute(FreshState()).Data; // Still Active
        Assert.Throws<InvalidOperationException>(() => new AdvanceFloor().Execute(state));
    }

    [Fact]
    public void AdvanceFloor_ResetsStatusToActive()
    {
        var state  = BuildWonState();
        var result = new AdvanceFloor().Execute(state).Data;

        Assert.Equal(RunStatus.Active, result.DungeonRun.Status);
    }

    // ── HealParty ───────────────────────────────────────────────────────────

    [Fact]
    public void HealParty_RestoresHpWhenAffordable()
    {
        var state = FreshState()
            .With(FreshState().Player with { Gold = 1000 })
            .With(Party.FromMembers(new[]
            {
                StarterFactory.CreateCreature("embrix", 0) with { CurrentHp = 1 }
            }));

        var result = new HealParty().Execute(state).Data;

        Assert.Equal(result.Party.Members[0].MaxHp, result.Party.Members[0].CurrentHp);
    }

    [Fact]
    public void HealParty_DeductsGold()
    {
        var state = FreshState().With(FreshState().Player with { Gold = 500 });
        var result = new HealParty().Execute(state).Data;

        Assert.True(result.Player.Gold < state.Player.Gold);
    }

    [Fact]
    public void HealParty_ThrowsWithInsufficientGold()
    {
        var state = FreshState().With(FreshState().Player with { Gold = 0 });
        Assert.Throws<InvalidOperationException>(() => new HealParty().Execute(state));
    }

    // ── SwapPartyMember ─────────────────────────────────────────────────────

    [Fact]
    public void SwapPartyMember_SwapsCreaturesBetweenPartyAndRoster()
    {
        // Build a state with a known party member and a roster creature
        var partyCreature  = StarterFactory.CreateCreature("embrix",   0);
        var rosterCreature = StarterFactory.CreateCreature("tidepaw",  1);
        var state = FreshState()
            .With(Party.FromMembers(new[] { partyCreature }))
            .With(new Roster { Creatures = new[] { rosterCreature }.ToList() });
        string partyCreatureId  = partyCreature.InstanceId;
        string rosterCreatureId = rosterCreature.InstanceId;

        var result = new SwapPartyMember(PartySlot: 0, RosterCreatureId: rosterCreatureId).Execute(state).Data;

        Assert.Equal(rosterCreatureId, result.Party.Members[0].InstanceId);
        Assert.Contains(result.Roster.Creatures, c => c.InstanceId == partyCreatureId);
    }

    [Fact]
    public void SwapPartyMember_ThrowsForInvalidRosterId()
    {
        var state = FreshState();
        Assert.Throws<InvalidOperationException>(() =>
            new SwapPartyMember(0, "nonexistent_id").Execute(state));
    }

    // ── AbandonRun ──────────────────────────────────────────────────────────

    [Fact]
    public void AbandonRun_SetsRunInactive()
    {
        var state  = new StartDungeonRun(Seed: 1).Execute(FreshState()).Data;
        var result = new AbandonRun().Execute(state).Data;

        Assert.False(result.DungeonRun.IsActive);
        Assert.Equal(RunStatus.Abandoned, result.DungeonRun.Status);
    }

    [Fact]
    public void AbandonRun_IncrementsRunsCompleted()
    {
        var state  = new StartDungeonRun(Seed: 1).Execute(FreshState()).Data;
        var result = new AbandonRun().Execute(state).Data;

        Assert.Equal(1, result.Player.TotalRunsCompleted);
    }

    [Fact]
    public void AbandonRun_ThrowsWhenNoActiveRun()
    {
        Assert.Throws<InvalidOperationException>(() => new AbandonRun().Execute(FreshState()));
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static GameData BuildWonState()
    {
        var state = new StartDungeonRun(Seed: 1).Execute(FreshState()).Data;
        return state.With(state.DungeonRun with { Status = RunStatus.Won });
    }
}
