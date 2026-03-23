using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Generates deterministic enemy parties for each dungeon floor.
/// Uses a seeded random so the same seed+floor always produces the same enemies.
/// </summary>
public static class DungeonGenerator
{
    public static Party GenerateEnemyParty(int floor, int seed, ISpeciesCatalog speciesCatalog, IGambitCatalog gambitCatalog)
    {
        var rng = new Pocklings.GameLogic.Core.DeterministicRng(seed ^ floor, 0);
        int tier = (floor - 1) / 10;
        int enemyCount = Math.Clamp(1 + floor / 5, 1, 6);

        var (damagePct, hpPct) = speciesCatalog.GetFloorModifiers(floor);

        var pool = speciesCatalog.GetEnemyPoolForTier(tier);
        var creatures = Enumerable.Range(0, enemyCount)
            .Select(i =>
            {
                var speciesId = pool[rng.Next(pool.Count)];
                var creature = StarterFactory.CreateCreature(speciesId, speciesCatalog, gambitCatalog, instanceIndex: i);
                creature = creature with { InstanceId = EnemyInstanceId(floor, i, speciesId) };

                // Apply floor-band modifiers: scale HP at creation, store damage
                // multiplier for the battle engine to use at attack time.
                if (hpPct != 100)
                {
                    int scaledHp = Math.Max(1, creature.MaxHp * hpPct / 100);
                    creature = creature with { MaxHp = scaledHp, CurrentHp = scaledHp };
                }
                if (damagePct != 100)
                    creature = creature with { DamageMultiplierPercent = damagePct };

                return creature;
            })
            .ToList();

        return Party.FromMembers(creatures);
    }

    /// <summary>Convenience overload that uses the default catalog configuration.</summary>
    public static Party GenerateEnemyParty(int floor, int seed)
    {
        var configs = PocklingGameRuntime.Default.Configs;
        return GenerateEnemyParty(floor, seed, configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>());
    }

    /// <summary>Gold rewarded upon clearing a floor.</summary>
    public static int GoldRewardForFloor(int floor)
        => 10 + floor * 5;

    private static string EnemyInstanceId(int floor, int ordinal, string speciesId)
        => $"enemy_f{floor}_{ordinal}_{speciesId}";
}
