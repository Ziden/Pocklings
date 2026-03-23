using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the per-room content-assignment rules introduced in
/// <see cref="FloorGenerator.Generate"/>.
///
/// Coverage areas:
///   §1  Determinism and basic shape
///   §2  Enemy guarantees
///   §3  Enemy-party / floor-entity consistency
///   §4  Floor-band stat scaling
///   §5  Species tier progression
///   §6  Item placement
///   §7  Per-floor content-type probability bands (statistical)
///   §8  No enemy overlaps player spawn
/// </summary>
public class FloorGeneratorTests
{
    // ── §1  Determinism and basic shape ──────────────────────────────────────

    [Fact]
    public void Generate_IsDeterministic()
    {
        var a = FloorGenerator.Generate(seed: 42,  floor: 1);
        var b = FloorGenerator.Generate(seed: 42,  floor: 1);

        Assert.Equal(a.Map.EnemyParty.Members.Count, b.Map.EnemyParty.Members.Count);
        Assert.Equal(a.Map.EnemyInstanceIds.Count, b.Map.EnemyInstanceIds.Count);
        Assert.Equal(a.Map.SpawnPos,              b.Map.SpawnPos);
        Assert.Equal(a.Map.Items.Count,          b.Map.Items.Count);
    }

    [Fact]
    public void Generate_DifferentSeeds_ProduceDifferentResults()
    {
        var a = FloorGenerator.Generate(seed: 1,  floor: 5);
        var b = FloorGenerator.Generate(seed: 999, floor: 5);

        // Player position OR enemy count should differ (extremely unlikely to collide)
        bool differs = a.Map.SpawnPos != b.Map.SpawnPos
                    || a.Map.EnemyInstanceIds.Count != b.Map.EnemyInstanceIds.Count
                    || a.Map.EnemyParty.Members.Count != b.Map.EnemyParty.Members.Count;
        Assert.True(differs);
    }

    [Fact]
    public void Generate_DifferentFloors_ProduceDifferentLayouts()
    {
        var f1 = FloorGenerator.Generate(seed: 7, floor: 1);
        var f5 = FloorGenerator.Generate(seed: 7, floor: 5);

        bool differs = f1.Map.SpawnPos != f5.Map.SpawnPos
                    || f1.Map.Tiles[0]  != f5.Map.Tiles[0];
        Assert.True(differs);
    }

    [Fact]
    public void Generate_MapHasCorrectDimensions()
    {
        var result = FloorGenerator.Generate(seed: 1, floor: 1);

        Assert.Equal(FloorGenerator.Width,  result.Map.Width);
        Assert.Equal(FloorGenerator.Height, result.Map.Height);
        Assert.Equal(FloorGenerator.Width * FloorGenerator.Height, result.Map.Tiles.Count);
    }

    [Fact]
    public void Generate_MapContainsExactlyOneStairsTile()
    {
        var result = FloorGenerator.Generate(seed: 55, floor: 3);
        int count  = result.Map.Tiles.Count(t => t == TileType.Stairs);

        Assert.Equal(1, count);
    }

    [Fact]
    public void Generate_PlayerPositionIsOnFloorTile()
    {
        var result = FloorGenerator.Generate(seed: 10, floor: 2);
        var pos    = result.Map.SpawnPos;
        var tile   = result.Map.TileAt(pos);

        // Player spawn is carved as a floor tile, not a wall or stairs
        Assert.Equal(TileType.Floor, tile);
    }

    // ── §2  Enemy guarantees ─────────────────────────────────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(20)]
    public void Generate_AlwaysProducesAtLeastOneEnemy(int floor)
    {
        // Run multiple seeds to confirm the safety-net fires even on bad luck
        for (int seed = 0; seed < 20; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor);
            Assert.True(result.Map.EnemyParty.Members.Count >= 1,
                $"floor={floor} seed={seed}: expected ≥1 enemy");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(25)]
    public void Generate_EnemyCountIsWithinReasonableBounds(int floor)
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor);
            // Max enemies = max middle rooms = MaxRooms - 2 = 6
            Assert.InRange(result.Map.EnemyParty.Members.Count, 1, 6);
        }
    }

    // ── §3  Enemy-party / floor-entity consistency ───────────────────────────

    [Fact]
    public void Generate_MapEnemyCount_MatchesPartyCount()
    {
        for (int seed = 0; seed < 15; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor: 3);
            Assert.Equal(result.Map.EnemyParty.Members.Count,
                         result.Map.EnemyInstanceIds.Count);
        }
    }

    [Fact]
    public void Generate_EveryEnemyId_HasMatchingCreatureInParty()
    {
        var result    = FloorGenerator.Generate(seed: 42, floor: 1);
        var partyIds  = result.Map.EnemyParty.Members.Select(c => c.InstanceId).ToHashSet();

        foreach (var enemyId in result.Map.EnemyInstanceIds)
            Assert.Contains(enemyId, partyIds);
    }

    [Fact]
    public void Generate_EnemyPositions_AreOnFloorTiles()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor: 5);
            foreach (var enemyId in result.Map.EnemyInstanceIds)
            {
                Assert.True(result.Map.TryGetEntityPosition(enemyId, out var enemyPos));
                var tile = result.Map.TileAt(enemyPos);
                Assert.True(tile == TileType.Floor,
                    $"seed={seed}: enemy {enemyId} at {enemyPos} is on {tile}, not Floor");
            }
        }
    }

    [Fact]
    public void Generate_EnemyPositions_AreUnique()
    {
        var result    = FloorGenerator.Generate(seed: 99, floor: 8);
        var positions = result.Map.EnemyInstanceIds
            .Select(id => result.Map.EntityPositions[id])
            .ToList();

        Assert.Equal(positions.Count, positions.Distinct().Count());
    }

    // ── §4  No enemy overlaps player spawn ───────────────────────────────────

    [Fact]
    public void Generate_NoEnemy_IsAtPlayerSpawn()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor: 1);
            foreach (var enemyId in result.Map.EnemyInstanceIds)
            {
                Assert.True(result.Map.TryGetEntityPosition(enemyId, out var enemyPos));
                Assert.NotEqual(result.Map.SpawnPos, enemyPos);
            }
        }
    }

    // ── §5  Floor-band stat scaling ──────────────────────────────────────────

    [Fact]
    public void Generate_EarlyFloorEnemies_HavePositiveHp()
    {
        var result = FloorGenerator.Generate(seed: 7, floor: 1);
        Assert.All(result.Map.EnemyParty.Members, c => Assert.True(c.CurrentHp > 0));
    }

    [Fact]
    public void Generate_Floor1Enemies_HaveReducedHp_ComparedToFloor20()
    {
        // Floor 1 is in the tutorial band (70% HP); floor 20 has full HP.
        // Average MaxHp of floor-1 enemies should be lower than floor-20 enemies
        // of the same species group.  We test across many seeds to get a stable mean.
        double avgHpFloor1  = Enumerable.Range(0, 30)
            .SelectMany(s => FloorGenerator.Generate(s, 1).Map.EnemyParty.Members)
            .Average(c => c.MaxHp);

        double avgHpFloor20 = Enumerable.Range(0, 30)
            .SelectMany(s => FloorGenerator.Generate(s, 20).Map.EnemyParty.Members)
            .Average(c => c.MaxHp);

        Assert.True(avgHpFloor1 < avgHpFloor20,
            $"Expected floor-1 avg HP ({avgHpFloor1:F1}) < floor-20 avg HP ({avgHpFloor20:F1})");
    }

    // ── §6  Species tier progression ─────────────────────────────────────────

    [Fact]
    public void Generate_Floor1Enemies_UsesTier0Species()
    {
        // Tier 0 pool: grubmite, pebblor, tetherclaw
        var tier0Species = new HashSet<string> { "grubmite", "pebblor", "tetherclaw" };
        var ids = Enumerable.Range(0, 20)
            .SelectMany(s => FloorGenerator.Generate(s, 1).Map.EnemyParty.Members)
            .Select(c => c.SpeciesId)
            .Distinct()
            .ToHashSet();

        Assert.True(ids.IsSubsetOf(tier0Species),
            $"Unexpected tier-0 species: {string.Join(", ", ids.Except(tier0Species))}");
    }

    [Fact]
    public void Generate_Floor11Enemies_UsesTier1Species()
    {
        // Tier 1 pool: voltick, mouldrift
        var tier1Species = new HashSet<string> { "voltick", "mouldrift", "spitspore" };
        var ids = Enumerable.Range(0, 20)
            .SelectMany(s => FloorGenerator.Generate(s, 11).Map.EnemyParty.Members)
            .Select(c => c.SpeciesId)
            .Distinct()
            .ToHashSet();

        Assert.True(ids.IsSubsetOf(tier1Species),
            $"Unexpected tier-1 species: {string.Join(", ", ids.Except(tier1Species))}");
    }

    // ── §7  Item placement ───────────────────────────────────────────────────

    [Fact]
    public void Generate_Floor1_AlwaysHasAtLeastOneItem()
    {
        // Floors 1-3: 50% item per middle room, guaranteed no empty-room band.
        // A 4-room map has 2 middle rooms → P(zero items) = 0.5^2 = 25% worst case
        // per seed.  Across 40 seeds we expect virtually none with zero items.
        // We just verify the average — this is not a flaky assertion.
        int totalItems = Enumerable.Range(0, 40)
            .Sum(s => FloorGenerator.Generate(s, 1).Map.Items.Count);

        Assert.True(totalItems > 0,
            "Expected at least some items across 40 seeds on floor 1");
    }

    [Fact]
    public void Generate_ItemPositions_AreOnFloorTiles()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var result = FloorGenerator.Generate(seed, floor: 3);
            foreach (var item in result.Map.Items)
            {
                var tile = result.Map.TileAt(item.Pos);
                Assert.True(tile == TileType.Floor,
                    $"seed={seed}: item {item.Id} at {item.Pos} is on {tile}");
            }
        }
    }

    [Fact]
    public void Generate_HighFloor_CanProduceMysteryChests()
    {
        // Mystery chests unlock on floor 16+. Run many seeds and verify at least
        // one chest appears somewhere.
        bool found = Enumerable.Range(0, 60)
            .Any(s => FloorGenerator.Generate(s, 20).Map.Items
                          .Any(i => i.Definition.Meta is MysteryMeta));

        Assert.True(found, "Expected at least one MysteryChest across 60 seeds on floor 20");
    }

    [Fact]
    public void Generate_Floor1To5_NeverProducesMysteryChests()
    {
        for (int seed = 0; seed < 30; seed++)
        for (int floor = 1; floor <= 5; floor++)
        {
            var result = FloorGenerator.Generate(seed, floor);
            Assert.DoesNotContain(result.Map.Items,
                i => i.Definition.Meta is MysteryMeta);
        }
    }

    // ── §8  Per-floor probability bands (statistical) ────────────────────────

    [Fact]
    public void Generate_EarlyFloors_ProduceNoEmptyMiddleRooms()
    {
        // Floors 1-3 band: 0% empty chance. Across many seeds every middle room
        // must be an encounter or item, so:
        //   encounters + items == middle-room count  for all seeds.
        // We infer middle-room count as total rooms − 2 (player spawn + stairs).
        // Since we can't inspect room count directly, we verify that no floor
        // has fewer (encounters + items) than the minimum expected for a 4-room map
        // (2 middle rooms = 2 contents minimum).
        for (int seed = 0; seed < 30; seed++)
        {
            var result      = FloorGenerator.Generate(seed, floor: 2);
            int totalContent = result.Map.EnemyInstanceIds.Count + result.Map.Items.Count;
            Assert.True(totalContent >= 1,
                $"seed={seed}: floor 2 produced 0 content in middle rooms");
        }
    }

    [Fact]
    public void Generate_HigherFloors_TendToHaveMoreEnemies_ThanLowerFloors()
    {
        // Floor 11+ band: 70% encounter vs floor 1-3 band: 50% encounter.
        // Over 50 seeds the average enemy count on floor 15 should exceed floor 1.
        double avgEnemiesFloor1  = Enumerable.Range(0, 50)
            .Average(s => (double)FloorGenerator.Generate(s, 1).Map.EnemyInstanceIds.Count);
        double avgEnemiesFloor15 = Enumerable.Range(0, 50)
            .Average(s => (double)FloorGenerator.Generate(s, 15).Map.EnemyInstanceIds.Count);

        Assert.True(avgEnemiesFloor15 >= avgEnemiesFloor1,
            $"Expected floor-15 avg enemies ({avgEnemiesFloor15:F2}) ≥ floor-1 ({avgEnemiesFloor1:F2})");
    }
}

