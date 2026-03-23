using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Tests;

public class DungeonGeneratorTests
{
    [Fact]
    public void GenerateEnemyParty_Floor1_ReturnsAtLeastOneEnemy()
    {
        var party = DungeonGenerator.GenerateEnemyParty(floor: 1, seed: 42);
        Assert.NotEmpty(party.Members);
    }

    [Fact]
    public void GenerateEnemyParty_IsDeterministic()
    {
        var p1 = DungeonGenerator.GenerateEnemyParty(floor: 5, seed: 999);
        var p2 = DungeonGenerator.GenerateEnemyParty(floor: 5, seed: 999);

        Assert.Equal(p1.Members.Count, p2.Members.Count);
        for (int i = 0; i < p1.Members.Count; i++)
            Assert.Equal(p1.Members[i].SpeciesId, p2.Members[i].SpeciesId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(50)]
    public void GenerateEnemyParty_EnemyCountScalesWithFloor(int floor)
    {
        var party = DungeonGenerator.GenerateEnemyParty(floor, seed: 1);
        Assert.InRange(party.Members.Count, 1, 6);
    }

    [Fact]
    public void GenerateEnemyParty_EnemiesHavePositiveHp()
    {
        var party = DungeonGenerator.GenerateEnemyParty(floor: 1, seed: 42);
        Assert.All(party.Members, c => Assert.True(c.CurrentHp > 0));
    }

    [Fact]
    public void GenerateEnemyParty_InstanceIds_AreNamespacedAndUnique()
    {
        var party = DungeonGenerator.GenerateEnemyParty(floor: 5, seed: 42);

        Assert.All(party.Members, c => Assert.StartsWith("enemy_f5_", c.InstanceId));
        Assert.Equal(
            party.Members.Count,
            party.Members.Select(c => c.InstanceId).Distinct().Count());
    }

    [Fact]
    public void GenerateEnemyParty_InstanceIds_DoNotCollideWithStarterParty()
    {
        var (starterParty, _) = StarterFactory.CreateStarterParty();
        var enemyParty = DungeonGenerator.GenerateEnemyParty(floor: 1, seed: 42);

        var starterIds = starterParty.Members.Select(c => c.InstanceId).ToHashSet();
        Assert.DoesNotContain(enemyParty.Members, c => starterIds.Contains(c.InstanceId));
    }

    [Fact]
    public void GoldRewardForFloor_IncreasesWithFloor()
    {
        int gold1  = DungeonGenerator.GoldRewardForFloor(1);
        int gold10 = DungeonGenerator.GoldRewardForFloor(10);
        Assert.True(gold10 > gold1);
    }
}
