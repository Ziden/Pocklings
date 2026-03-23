using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Tests;

public class BattleEngineTests
{
    private static CreatureInstance MakeCreature(string speciesId, string instanceId = "test")
        => StarterFactory.CreateCreature(speciesId, 0) with { InstanceId = instanceId };

    [Fact]
    public void ExecuteRound_DealsDamage_ToBothSides()
    {
        var player = Party.FromMembers(new[] { MakeCreature("embrix",   "p1") });
        var enemy  = Party.FromMembers(new[] { MakeCreature("tidepaw",  "e1") });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 42, rngCounter: 1);

        // At least one side should have taken damage (extremely high probability with power-40 moves)
        bool playerTookDamage = result.UpdatedPlayerParty.Members[0].CurrentHp < player.Members[0].MaxHp;
        bool enemyTookDamage  = result.UpdatedEnemyParty.Members[0].CurrentHp  < enemy.Members[0].MaxHp;

        Assert.True(playerTookDamage || enemyTookDamage,
            "At least one side should take damage in a round.");
        Assert.NotEmpty(result.Log);
    }

    [Fact]
    public void ExecuteRound_IsDeterministic_SameSeedSameResult()
    {
        var player = Party.FromMembers(new[] { MakeCreature("voltick",  "p1") });
        var enemy  = Party.FromMembers(new[] { MakeCreature("tidepaw",  "e1") });

        var result1 = BattleEngine.ExecuteRound(player, enemy, rngSeed: 999, rngCounter: 3);
        var result2 = BattleEngine.ExecuteRound(player, enemy, rngSeed: 999, rngCounter: 3);

        Assert.Equal(result1.UpdatedPlayerParty.Members[0].CurrentHp,
                     result2.UpdatedPlayerParty.Members[0].CurrentHp);
        Assert.Equal(result1.UpdatedEnemyParty.Members[0].CurrentHp,
                     result2.UpdatedEnemyParty.Members[0].CurrentHp);
    }

    [Fact]
    public void ExecuteRound_DifferentSeeds_ProduceDifferentResults()
    {
        // Use a neutral matchup so the RNG variance (90–110%) produces
        // different remaining HP values across seeds.
        // embrix vs embrix: gambit value 2 * [90..110] / 100 → 1 or 2, never a one-shot.
        var player = Party.FromMembers(new[] { MakeCreature("embrix",  "p1") });
        var enemy  = Party.FromMembers(new[] { MakeCreature("embrix", "e1") });

        var results = Enumerable.Range(0, 20)
            .Select(i => BattleEngine.ExecuteRound(player, enemy, rngSeed: i, rngCounter: 1))
            .Select(r => r.UpdatedEnemyParty.Members[0].CurrentHp)
            .ToList();

        // Not all results should be identical (overwhelming probability)
        Assert.True(results.Distinct().Count() > 1, "Different seeds should produce varied damage.");
    }

    [Fact]
    public void ExecuteRound_FaintedCreature_DoesNotAct()
    {
        var fainted = MakeCreature("embrix",   "p1") with { CurrentHp = 0 };
        var alive   = MakeCreature("tidepaw",  "p2");

        var player = Party.FromMembers(new[] { fainted, alive });
        var enemy  = Party.FromMembers(new[] { MakeCreature("grubmite", "e1") });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 1);

        // Fainted p1 should still be fainted, not gain HP
        Assert.True(result.UpdatedPlayerParty.Members[0].IsFainted);
    }

    [Fact]
    public void ExecuteRound_NoEnemiesAlive_ResultsInNoEnemyActions()
    {
        var player = Party.FromMembers(new[] { MakeCreature("embrix", "p1") });
        var deadEnemy = MakeCreature("grubmite", "e1") with { CurrentHp = 0 };
        var enemy  = Party.FromMembers(new[] { deadEnemy });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 1);

        // Player HP should be unchanged (no enemy can attack)
        Assert.Equal(player.Members[0].CurrentHp, result.UpdatedPlayerParty.Members[0].CurrentHp);
    }

    [Fact]
    public void ExecuteRound_BurnAppliedByEmber_CausesDamageNextTick()
    {
        // Ember has 10% burn chance. We'll seed until burn fires, then check status damage.
        // Instead of relying on chance, directly inject a burned creature.
        var burned = MakeCreature("tidepaw", "p1") with
        {
            Status = StatusEffect.Burn,
            CurrentHp = 50
        };

        var player = Party.FromMembers(new[] { burned });
        var enemy  = Party.FromMembers(new[] { MakeCreature("grubmite", "e1") with { CurrentHp = 0 } });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 1);

        // Burn deals 1/8 max HP per round
        int expectedStatusDmg = Math.Max(1, burned.MaxHp / 8);
        Assert.True(result.UpdatedPlayerParty.Members[0].CurrentHp < burned.CurrentHp,
            "Burned creature should lose HP from status damage.");
        Assert.Contains(result.Log, l => l.EventType == BattleEventType.StatusDamage);
    }

    [Fact]
    public void ExecuteRound_ParalyzedCreature_SometimesSkipsTurn()
    {
        // Paralysis has 25% chance. With a fixed seed that triggers paralysis freeze:
        var paralyzed = MakeCreature("voltick", "p1") with { Status = StatusEffect.Paralysis };
        var player = Party.FromMembers(new[] { paralyzed });
        var enemy  = Party.FromMembers(new[] { MakeCreature("grubmite", "e1") });

        // Run 20 rounds with different rng counters, expect at least one CantMove entry
        bool caughtParalyze = false;
        for (int i = 0; i < 20; i++)
        {
            // Reinit paralyzed with full HP so it doesn't faint
            var p = paralyzed with { CurrentHp = paralyzed.MaxHp };
            var result2 = BattleEngine.ExecuteRound(
                Party.FromMembers(new[] { p }),
                Party.FromMembers(new[] { MakeCreature("grubmite", "e1") }),
                rngSeed: i * 37, rngCounter: i);

            if (result2.Log.Any(l => l.EventType == BattleEventType.CantMove))
            {
                caughtParalyze = true;
                break;
            }
        }

        Assert.True(caughtParalyze, "Paralysis should prevent movement at least once in 20 tries.");
    }

    [Fact]
    public void Paralysis_SpeedMultiplier_IsHalf()
    {
        // Unit test for the contract that BuildTurnOrder now uses.
        Assert.Equal(0.5f, (float)StatusEffectProperties.SpeedMultiplier(StatusEffect.Paralysis));
        Assert.Equal(1.0f, (float)StatusEffectProperties.SpeedMultiplier(StatusEffect.None));
        Assert.Equal(1.0f, (float)StatusEffectProperties.SpeedMultiplier(StatusEffect.Burn));
        Assert.Equal(1.0f, (float)StatusEffectProperties.SpeedMultiplier(StatusEffect.Confusion));
    }

    [Fact]
    public void ExecuteRound_EnemyTargetsLowestHpAlly_NotLeader()
    {
        var leader = MakeCreature("embrix", "leader") with
        {
            CurrentHp = 100,
            MaxHp = 100,
            RuleSheet = RuleSheet.Empty
        };
        var ally = MakeCreature("tidepaw", "ally") with
        {
            CurrentHp = 10,
            MaxHp = 100,
            RuleSheet = RuleSheet.Empty
        };
        var enemyAttacker = MakeCreature("grubmite", "enemy") with
        {
            CurrentHp = 9999,
            MaxHp = 9999,
            RuleSheet = new RuleSheet("_t", "T", new[]
            {
                new RuleSlot(RuleCondition.Always, "grubmite_gnaw") { Phase = GambitEvent.OnAttack, Force = true },
            })
        };

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { leader, ally }),
            Party.FromMembers(new[] { enemyAttacker }),
            rngSeed: 7, rngCounter: 0);

        var leaderAfter = result.UpdatedPlayerParty.Members.First(c => c.InstanceId == "leader");
        var allyAfter = result.UpdatedPlayerParty.Members.First(c => c.InstanceId == "ally");

        Assert.Equal(leader.CurrentHp, leaderAfter.CurrentHp);
        Assert.True(allyAfter.CurrentHp < ally.CurrentHp);
        Assert.Contains(result.Log, e =>
            e.EventType == BattleEventType.Attack &&
            e.ActorId == "enemy" &&
            e.TargetId == "ally");
    }
}
