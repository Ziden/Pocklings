using System.Text.Json;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for Mystery-Dungeon floor mechanics:
///   GridPos JSON serialization (regression for the infinite-cycle crash)
///   StateHasher with a populated FloorMap
///   StartFloor, MoveOnFloor, FinishFloorCombat, DescendStairs commands
/// </summary>
public class FloorTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GameData StartRunState(int seed = 42) =>
        new StartDungeonRun(Seed: seed).Execute(GameData.CreateNew("p1")).Data;

    /// <summary>
    /// A 5×5 test map:
    ///   # # # # #
    ///   # . . . #
    ///   # . . . #
    ///   # . . S #   (Stairs at 3,3)
    ///   # # # # #
    ///
    /// Walls on border, floor inside, stairs at (3,3).
    /// Player placed at <paramref name="player"/>.
    /// Optional enemy at <paramref name="enemyPos"/> with id <paramref name="enemyId"/>.
    /// </summary>
    private static DungeonFloorMap MakeMap(
        GridPos  player,
        GridPos? enemyPos = null,
        string   enemyId  = "e1")
    {
        var tiles = new TileType[5 * 5];
        for (int y = 0; y < 5; y++)
        for (int x = 0; x < 5; x++)
        {
            bool border = x == 0 || x == 4 || y == 0 || y == 4;
            tiles[y * 5 + x] = border ? TileType.Wall : TileType.Floor;
        }
        tiles[3 * 5 + 3] = TileType.Stairs; // (3,3)

        var enemyIds = enemyPos.HasValue
            ? new[] { enemyId }
            : Array.Empty<string>();
        var entityPositions = enemyPos.HasValue
            ? new Dictionary<string, GridPos> { [enemyId] = enemyPos.Value }
            : new Dictionary<string, GridPos>();

        var enemyParty = enemyPos.HasValue
            ? Party.FromMembers(new[] {
                StarterFactory.CreateCreature("grubmite", instanceIndex: 0) with { InstanceId = enemyId }
            })
            : new Party();

        return new DungeonFloorMap
        {
            Width     = 5,
            Height    = 5,
            Tiles     = tiles,
            SpawnPos  = player,
            EnemyInstanceIds = enemyIds,
            EntityPositions = entityPositions,
            EnemyParty = enemyParty,
        };
    }

    /// <summary>Active-run state with a specific floor map and run status.</summary>
    private static GameData StateWithFloor(
        DungeonFloorMap map,
        RunStatus runStatus = RunStatus.Active)
    {
        var base_  = StartRunState();
        var run    = base_.DungeonRun with { Status = runStatus };
        return base_.With(run).With(map);
    }

    // ── §1 GridPos serialization (regression: infinite cycle bug) ────────────

    [Fact]
    public void GridPos_SerializesTo_XandY_Only()
    {
        var pos  = new GridPos(3, 7);
        var json = JsonSerializer.Serialize(pos);

        // Must contain X and Y values
        Assert.Contains("\"x\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"y\"", json, StringComparison.OrdinalIgnoreCase);

        // Must NOT contain neighbour properties (these caused the infinite cycle)
        Assert.DoesNotContain("\"north\"",  json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"south\"",  json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"west\"",   json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"east\"",   json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GridPos_RoundTrips_ThroughJson()
    {
        var original    = new GridPos(5, 11);
        var json        = JsonSerializer.Serialize(original);
        var deserialized = JsonSerializer.Deserialize<GridPos>(json);

        Assert.Equal(original.X, deserialized.X);
        Assert.Equal(original.Y, deserialized.Y);
    }

    // ── §2 StateHasher with FloorMap ────────────────────────────────────────

    [Fact]
    public void StateHasher_WithPopulatedFloorMap_DoesNotThrow()
    {
        var base_ = StartRunState();
        var state = base_.With(MakeMap(new GridPos(2, 2), new GridPos(2, 1)));

        // Must not throw (previously caused JsonException: object cycle)
        var hash = StateHasher.Hash(state);

        Assert.NotEmpty(hash);
        Assert.Equal(64, hash.Length); // SHA-256 → 32 bytes → 64 hex chars
    }

    [Fact]
    public void StateHasher_FloorMap_HashIsDeterministic()
    {
        var state = StartRunState().With(MakeMap(new GridPos(1, 1)));
        var h1    = StateHasher.Hash(state);
        var h2    = StateHasher.Hash(state);

        Assert.Equal(h1, h2);
    }

    // ── §3 StartFloor ────────────────────────────────────────────────────────

    [Fact]
    public void StartFloor_GeneratesNonEmptyMap()
    {
        var state  = StartRunState();
        var result = new StartFloor().Execute(state).Data;

        Assert.True(result.FloorMap!.Width  > 0, "Width should be > 0");
        Assert.True(result.FloorMap.Height > 0, "Height should be > 0");
        Assert.NotEmpty(result.FloorMap.Tiles);
    }

    [Fact]
    public void StartFloor_MapHasAtLeastOneFloorTile()
    {
        var result = new StartFloor().Execute(StartRunState()).Data;
        Assert.Contains(result.FloorMap!.Tiles, t => t == TileType.Floor);
    }

    [Fact]
    public void StartFloor_MapHasStairsTile()
    {
        var result = new StartFloor().Execute(StartRunState()).Data;
        var map    = result.FloorMap!;
        bool hasStairs = map.Tiles.Contains(TileType.Stairs);
        Assert.True(hasStairs, "Floor map must contain a stairs tile.");
    }

    [Fact]
    public void StartFloor_PlayerIsOnFloorTile()
    {
        var result = new StartFloor().Execute(StartRunState()).Data;
        var map    = result.FloorMap!;
        Assert.Equal(TileType.Floor, map.TileAt(map.GetPrimaryPlayerPos()));
    }

    [Fact]
    public void StartFloor_EnemiesAreOnFloorTiles()
    {
        var result = new StartFloor().Execute(StartRunState()).Data;
        var map    = result.FloorMap!;
        foreach (var enemyId in map.EnemyInstanceIds)
            Assert.True(
                map.TryGetEntityPosition(enemyId, out var enemyPos)
                && map.TileAt(enemyPos) == TileType.Floor);
    }

    [Fact]
    public void StartFloor_EnemiesAreAtLeast5TilesFromPlayer()
    {
        var result = new StartFloor().Execute(StartRunState()).Data;
        var map    = result.FloorMap!;
        var playerPos = map.GetPrimaryPlayerPos();
        foreach (var enemyId in map.EnemyInstanceIds)
        {
            Assert.True(map.TryGetEntityPosition(enemyId, out var enemyPos));
            Assert.True(enemyPos.ManhattanTo(playerPos) >= 5,
                $"Enemy {enemyId} at {enemyPos} is too close to player at {playerPos}.");
        }
    }

    [Fact]
    public void StartFloor_IsDeterministic_SameSeed_SameMap()
    {
        var m1 = new StartFloor().Execute(StartRunState(seed: 7)).Data.FloorMap!;
        var m2 = new StartFloor().Execute(StartRunState(seed: 7)).Data.FloorMap!;

        Assert.Equal(m1.Width,     m2.Width);
        Assert.Equal(m1.Height,    m2.Height);
        Assert.Equal(m1.GetPrimaryPlayerPos(), m2.GetPrimaryPlayerPos());
        Assert.Equal(m1.Tiles.Count, m2.Tiles.Count);
        for (int i = 0; i < m1.Tiles.Count; i++)
            Assert.Equal(m1.Tiles[i], m2.Tiles[i]);
    }

    [Fact]
    public void StartFloor_FiresFloorStartedEvent()
    {
        var outcome = new StartFloor().Execute(StartRunState());
        Assert.Contains(outcome.Events, e => e is FloorStarted);
    }

    [Fact]
    public void StartFloor_ThrowsIfRunNotActive()
    {
        var state = GameData.CreateNew("p1"); // no active run
        Assert.Throws<InvalidOperationException>(() => new StartFloor().Execute(state));
    }

    // ── §4 MoveOnFloor ───────────────────────────────────────────────────────

    [Fact]
    public void MoveOnFloor_ValidMove_UpdatesPlayerPosition()
    {
        // Player at (2,2), North → (2,1) which is Floor
        var state  = StateWithFloor(MakeMap(new GridPos(2, 2)));
        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.Equal(new GridPos(2, 1), result.FloorMap!.GetPrimaryPlayerPos());
    }

    [Fact]
    public void MoveOnFloor_ValidMove_FiresPlayerMovedEvent()
    {
        var state   = StateWithFloor(MakeMap(new GridPos(2, 2)));
        var outcome = new MoveOnFloor(MoveDir.North).Execute(state);
        Assert.Contains(outcome.Events, e => e is PlayerMoved);
    }

    [Fact]
    public void MoveOnFloor_WallBlocked_PlayerPositionUnchanged()
    {
        // Player at (1,1), North → (1,0) is Wall
        var state  = StateWithFloor(MakeMap(new GridPos(1, 1)));
        var before = state.FloorMap!.GetPrimaryPlayerPos();
        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        Assert.Equal(before, result.FloorMap!.GetPrimaryPlayerPos());
    }

    [Fact]
    public void MoveOnFloor_WallBlocked_NoEventsEmitted()
    {
        var state   = StateWithFloor(MakeMap(new GridPos(1, 1)));
        var outcome = new MoveOnFloor(MoveDir.North).Execute(state);
        Assert.Empty(outcome.Events);
    }

    [Fact]
    public void MoveOnFloor_BumpEnemy_PlayerStaysOnCurrentTile()
    {
        // Player at (2,2), enemy at (2,1); moving North → bump
        var map    = MakeMap(new GridPos(2, 2), enemyPos: new GridPos(2, 1));
        var state  = StateWithFloor(map);
        var result = new MoveOnFloor(MoveDir.North).Execute(state).Data;

        // Player must NOT have moved
        Assert.Equal(new GridPos(2, 2), result.FloorMap!.GetPrimaryPlayerPos());
    }

    [Fact]
    public void MoveOnFloor_BumpEnemy_FiresFloorTickCompleted()
    {
        var map     = MakeMap(new GridPos(2, 2), enemyPos: new GridPos(2, 1));
        var outcome = new MoveOnFloor(MoveDir.North).Execute(StateWithFloor(map));
        Assert.Contains(outcome.Events, e => e is FloorTickCompleted);
    }

    [Fact]
    public void MoveOnFloor_Stairs_PlayerMovesToStairsTile()
    {
        // Player at (3,2), move South → (3,3) = Stairs
        var state  = StateWithFloor(MakeMap(new GridPos(3, 2)));
        var result = new MoveOnFloor(MoveDir.South).Execute(state).Data;
        Assert.Equal(new GridPos(3, 3), result.FloorMap!.GetPrimaryPlayerPos());
    }

    [Fact]
    public void MoveOnFloor_Stairs_FiresStairsReachedEvent()
    {
        var state   = StateWithFloor(MakeMap(new GridPos(3, 2)));
        var outcome = new MoveOnFloor(MoveDir.South).Execute(state);
        Assert.Contains(outcome.Events, e => e is StairsReached);
    }

    [Fact]
    public void MoveOnFloor_Enemy_ChasesMoves_CloserToPlayer()
    {
        // Player at (1,1); enemy at (3,1) — 2 tiles away.
        // After player moves (any valid step), enemy should step toward player.
        var map     = MakeMap(new GridPos(1, 1), enemyPos: new GridPos(3, 1));
        var state   = StateWithFloor(map);
        var beforeDist = new GridPos(3, 1).ManhattanTo(new GridPos(1, 1));

        var result   = new MoveOnFloor(MoveDir.South).Execute(state).Data; // player moves to (1,2)
        var newPlayer = result.FloorMap!.GetPrimaryPlayerPos();
        var newEnemy  = result.FloorMap.EntityPositions["e1"];

        Assert.True(newEnemy.ManhattanTo(newPlayer) <= beforeDist,
            "Enemy should have stepped toward the player.");
    }

    [Fact]
    public void MoveOnFloor_ThrowsIfRunNotActive()
    {
        var state = GameData.CreateNew("p1").With(MakeMap(new GridPos(2, 2)));
        Assert.Throws<InvalidOperationException>(() =>
            new MoveOnFloor(MoveDir.North).Execute(state));
    }

    // ── §5 DescendStairs ─────────────────────────────────────────────────────

    private static GameData StateOnStairs()
    {
        // Player sitting on the stairs tile (3,3)
        return StateWithFloor(MakeMap(new GridPos(3, 3)));
    }

    [Fact]
    public void DescendStairs_IncrementsFloorByOne()
    {
        var state  = StateOnStairs();
        var before = state.DungeonRun.CurrentFloor;
        var result = new DescendStairs().Execute(state).Data;
        Assert.Equal(before + 1, result.DungeonRun.CurrentFloor);
    }

    [Fact]
    public void DescendStairs_AwardsGoldToPlayer()
    {
        var state  = StateOnStairs();
        var before = state.Player.Gold;
        var result = new DescendStairs().Execute(state).Data;
        Assert.True(result.Player.Gold > before, "Player gold should increase after descending stairs.");
    }

    [Fact]
    public void DescendStairs_ClearsFloorMap()
    {
        var result = new DescendStairs().Execute(StateOnStairs()).Data;
        // Width == 0 indicates an empty/reset map (ready for StartFloor)
        Assert.Equal(0, result.FloorMap!.Width);
    }

    [Fact]
    public void DescendStairs_FiresFloorAdvancedEvent()
    {
        var outcome = new DescendStairs().Execute(StateOnStairs());
        Assert.Contains(outcome.Events, e => e is FloorAdvanced);
    }

    [Fact]
    public void DescendStairs_ThrowsIfPlayerNotOnStairsTile()
    {
        // Player at (2,2) which is Floor, not Stairs
        var state = StateWithFloor(MakeMap(new GridPos(2, 2)));
        Assert.Throws<InvalidOperationException>(() => new DescendStairs().Execute(state));
    }

    [Fact]
    public void DescendStairs_ThrowsIfRunNotActive()
    {
        // No active run
        var state = GameData.CreateNew("p1").With(MakeMap(new GridPos(3, 3)));
        Assert.Throws<InvalidOperationException>(() => new DescendStairs().Execute(state));
    }

    [Fact]
    public void DescendStairs_ResetsRunStatusToActive()
    {
        // Even if somehow status was Won, descent resets it
        var s = StateOnStairs();
        var state = s.With(s.DungeonRun with { Status = RunStatus.Won });
        var result = new DescendStairs().Execute(state).Data;
        Assert.Equal(RunStatus.Active, result.DungeonRun.Status);
    }
}
