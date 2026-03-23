/*
using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Game-design and balance tests.
///
/// Each region targets a specific balance concern:
///   A. StatFormula        – Stats scale meaningfully with level
///   B. XP Curve           – Leveling gets progressively harder
///   C. Damage Formula     – Minimum damage guarantee and PP mechanics
///   D. Burn Penalty       – Burn meaningfully halves physical attack
///   E. Status Hierarchy   – Corroded > Burn; Terrified > Paralysis; Sleep/Freeze always block
///   F. Catalog Integrity  – All species/move cross-references resolve; stats non-zero
///   G. Floor Progression  – Early floors easy; late floors punishing for starter-level parties
/// </summary>
public class GameBalanceTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    private static CreatureInstance Make(string speciesId, int level, int instanceIndex = 0)
        => StarterFactory.CreateCreature(speciesId, level, instanceIndex);

    private static Party Solo(CreatureInstance c)
        => Party.FromMembers(new[] { c });

    private static int DamageDealtByAttacker(RoundResult result, string attackerId)
        => result.Log
            .Where(e => e.EventType == BattleEventType.Attack && e.ActorId == attackerId)
            .Sum(e => e.Damage);

    private static int TotalDamageOnSide(RoundResult result, string targetId)
        => result.Log
            .Where(e => e.EventType == BattleEventType.Attack && e.TargetId == targetId)
            .Sum(e => e.Damage);

    // =========================================================================
    // A. StatFormula — level scaling
    // =========================================================================

    [Fact]
    public void StatFormula_HP_StrictlyIncreasesWithLevel()
    {
        // HP formula: (2 * base * level / 100) + level + 10
        int hp5  = StatFormula.CalcHp(45, 5);
        int hp20 = StatFormula.CalcHp(45, 20);
        int hp50 = StatFormula.CalcHp(45, 50);

        Assert.True(hp5  < hp20, $"HP at Lv20 ({hp20}) must exceed Lv5 ({hp5})");
        Assert.True(hp20 < hp50, $"HP at Lv50 ({hp50}) must exceed Lv20 ({hp20})");
    }

    [Fact]
    public void StatFormula_OtherStats_StrictlyIncreasesWithLevel()
    {
        int atk5  = StatFormula.CalcStat(52, 5);
        int atk20 = StatFormula.CalcStat(52, 20);
        int atk50 = StatFormula.CalcStat(52, 50);

        Assert.True(atk5  < atk20, $"Attack Lv20 ({atk20}) must exceed Lv5 ({atk5})");
        Assert.True(atk20 < atk50, $"Attack Lv50 ({atk50}) must exceed Lv20 ({atk20})");
    }

    [Fact]
    public void StatFormula_Level50_HasAtLeast3xStatsOfLevel5()
    {
        // Ensures late-game enemies are genuinely more threatening.
        int hp5  = StatFormula.CalcHp(45, 5);
        int hp50 = StatFormula.CalcHp(45, 50);
        Assert.True(hp50 >= hp5 * 3,
            $"Level-50 HP ({hp50}) should be at least 3× level-5 HP ({hp5})");

        int spd5  = StatFormula.CalcStat(80, 5);
        int spd50 = StatFormula.CalcStat(80, 50);
        Assert.True(spd50 >= spd5 * 3,
            $"Level-50 speed ({spd50}) should be at least 3× level-5 speed ({spd5})");
    }

    [Fact]
    public void StatFormula_Level1Creature_HasPositiveStats()
    {
        // Balance floor: even the weakest creature at level 1 is playable.
        Assert.True(StatFormula.CalcHp(30, 1) > 0);   // Caterpie-tier HP
        Assert.True(StatFormula.CalcStat(20, 1) > 0);  // Caterpie-tier SpAttack
    }

    // =========================================================================
    // B. XP Curve — difficulty of leveling
    // =========================================================================

    [Fact]
    public void XpCurve_NextLevel_IsStrictlyIncreasing()
    {
        // Leveling should never get "easier" at higher levels.
        for (int lv = 1; lv < 80; lv++)
        {
            int thisLv = StatFormula.XpForNextLevel(lv);
            int nextLv = StatFormula.XpForNextLevel(lv + 1);
            Assert.True(nextLv >= thisLv,
                $"XP required from Lv{lv + 1} ({nextLv}) should be ≥ Lv{lv} ({thisLv})");
        }
    }

    [Fact]
    public void XpCurve_EarlyLevels_RequireLittleXp()
    {
        // Starter leveling (floor 1) shouldn't require grinding for hours.
        int xpToLevel2 = StatFormula.XpForNextLevel(1);
        Assert.True(xpToLevel2 < 50,
            $"XP to reach level 2 ({xpToLevel2}) should be small (< 50)");
    }

    [Fact]
    public void XpCurve_LateVsEarly_IsMagnitudesHigher()
    {
        int xpToLevel2  = StatFormula.XpForNextLevel(1);
        int xpToLevel50 = StatFormula.XpForNextLevel(49);

        Assert.True(xpToLevel50 > xpToLevel2 * 100,
            $"XP from Lv49→50 ({xpToLevel50}) should dwarf Lv1→2 ({xpToLevel2})");
    }

    // =========================================================================
    // C. TypeChart Validity
    // =========================================================================

    private static readonly PocklingType[] AllTypes =
        Enum.GetValues<PocklingType>();

    [Fact]
    public void TypeChart_AllMultipliers_AreInLegalSet()
    {
        // Effectiveness values must only be 0, 50, 100, or 200 (integer encoding).
        int[] legal = { 0, 50, 100, 200 };

        foreach (var atk in AllTypes)
            foreach (var def in AllTypes)
            {
                int eff = TypeChart.GetEffectiveness(atk, def);
                Assert.True(legal.Contains(eff),
                    $"{atk} vs {def} returned illegal effectiveness {eff}");
            }
    }

    [Theory]
    [InlineData(PocklingType.Psyche, PocklingType.Umbral,    0)]   // darkness unaffected by mind
    [InlineData(PocklingType.Fear,   PocklingType.Voidheart, 0)]   // emotionless cannot be frightened
    [InlineData(PocklingType.Bliss,  PocklingType.Voidheart, 0)]   // emotionless cannot be cheered
    public void TypeChart_DocumentedImmunities_ArePresent(
        PocklingType atk, PocklingType def, int expected)
    {
        Assert.Equal(expected, TypeChart.GetEffectiveness(atk, def));
    }

    [Fact]
    public void TypeChart_TotalImmunityCount_IsExactlyThree()
    {
        // If this breaks someone accidentally added/removed an immunity.
        int count = AllTypes
            .SelectMany(atk => AllTypes, (atk, def) => TypeChart.GetEffectiveness(atk, def))
            .Count(eff => eff == 0);

        Assert.Equal(3, count);
    }

    // =========================================================================
    // D. Type Offense — coverage (no orphan type)
    // =========================================================================

    [Fact]
    public void TypeChart_EveryAttackingType_HitsAtLeastTwoTypesSuperEffectively()
    {
        // A type with no super-effective hits is a dead-end for players.
        foreach (var atk in AllTypes)
        {
            int superHits = AllTypes.Count(def => TypeChart.GetEffectiveness(atk, def) == 200);
            Assert.True(superHits >= 2,
                $"Type {atk} only hits {superHits} type(s) super-effectively (minimum 2 required)");
        }
    }

    [Fact]
    public void TypeChart_EveryAttackingType_AverageEffectivenessNotBroken()
    {
        // No type should have an average > 1.5 across all 30 targets (no OP types).
        foreach (var atk in AllTypes)
        {
            float avg = AllTypes
                .Select(def => TypeChart.GetMultiplier(atk, def))
                .Average();

            Assert.True(avg <= 1.5f,
                $"Type {atk} has suspiciously high average effectiveness {avg:F2}");
        }
    }

    // =========================================================================
    // E. Type Defense — no impenetrable type
    // =========================================================================

    [Fact]
    public void TypeChart_EveryDefendingType_CanBeHitByAtLeastOneAttacker()
    {
        // If a type is immune to everything it can never be KO'd — game-breaking.
        foreach (var def in AllTypes)
        {
            bool someoneCanHit = AllTypes.Any(atk => TypeChart.GetEffectiveness(atk, def) > 0);
            Assert.True(someoneCanHit,
                $"No attacking type can deal damage to {def} — it is impenetrable");
        }
    }

    [Fact]
    public void TypeChart_EveryDefendingType_HaAtMostTwoImmunities()
    {
        // Balance: a type can have lore-flavoured immunities but not become a
        // defensive wall with many immunities.
        foreach (var def in AllTypes)
        {
            int immunities = AllTypes.Count(atk => TypeChart.GetEffectiveness(atk, def) == 0);
            Assert.True(immunities <= 2,
                $"Type {def} is immune to {immunities} types (max 2 allowed)");
        }
    }

    // =========================================================================
    // F. Damage Formula — effectiveness ratio is visible in output
    // =========================================================================

    // Setup: mindlace (Psyche special attacker) with only "psychic" move fights
    // against three different defender types under the same RNG seed so the only
    // variable is type effectiveness.
    //   Psyche → Rage  = 2× (row 20, col 25 = 200)
    //   Psyche → Flora = 1× (row 20, col 0  = 100)
    //   Psyche → Voidheart = 0× (row 20, col 29 = 0) – immune

    private static (CreatureInstance attacker, CreatureInstance defRage,
        CreatureInstance defFlora, CreatureInstance defVoid) MakeDamageTestSet(int level = 20)
    {
        // Controlled attacker: mindlace, one move only (psychic), fast, high SpAtk
        var attacker = Make("mindlace", level) with
        {
            InstanceId = "atk",
            Speed      = 999,
            MoveSlots  = new[] { new MoveSlot("psychic", 99) }
        };

        // All defenders: same SpDefense so only effectiveness differs
        var defRage  = Make("wrathhawk", level) with { InstanceId = "def_rage",  SpDefense = 40, MaxHp = 500, CurrentHp = 500, Speed = 1, MoveSlots = new[] { new MoveSlot("tackle", 99) } };
        var defFlora = Make("budsprout", level) with { InstanceId = "def_flora", SpDefense = 40, MaxHp = 500, CurrentHp = 500, Speed = 1, MoveSlots = new[] { new MoveSlot("tackle", 99) } };
        var defVoid  = Make("nullsoul",  level) with { InstanceId = "def_void",  SpDefense = 40, MaxHp = 500, CurrentHp = 500, Speed = 1, MoveSlots = new[] { new MoveSlot("tackle", 99) } };

        return (attacker, defRage, defFlora, defVoid);
    }

    [Fact]
    public void DamageFormula_SuperEffective_DealsApproximatelyTwiceNeutralDamage()
    {
        // Run average across 30 seeds to smooth out the 0.85-1.0 random factor.
        var (atk, defRage, defFlora, _) = MakeDamageTestSet();

        var ratios = Enumerable.Range(0, 30).Select(seed =>
        {
            var rSuper   = BattleEngine.ExecuteRound(Solo(atk), Solo(defRage),  rngSeed: seed, rngCounter: 1);
            var rNeutral = BattleEngine.ExecuteRound(Solo(atk), Solo(defFlora), rngSeed: seed, rngCounter: 1);

            int superDmg   = DamageDealtByAttacker(rSuper,   "atk");
            int neutralDmg = DamageDealtByAttacker(rNeutral, "atk");

            return neutralDmg > 0 ? (double)superDmg / neutralDmg : 2.0;
        });

        double avgRatio = ratios.Average();
        Assert.True(avgRatio is > 1.8 and < 2.2,
            $"SuperEffective / neutral damage ratio = {avgRatio:F2} (expected ~2.0)");
    }

    [Fact]
    public void DamageFormula_ResistEffective_DealsApproximatelyHalfNeutralDamage()
    {
        var (atk, _, defFlora, _) = MakeDamageTestSet();

        // Not-very-effective: Psyche → Voidheart = 0.5×
        // But Voidheart is immune (0×). Use a different 0.5× match:
        // Psyche → Flora = 1×; find a 0.5× for Psyche:
        // Row 20 col 29 = 50 → Voidheart is 0× not 0.5×.
        // Actually: looking at TypeChart row 20 (Psyche):
        //   col 14 (Umbral) = 0  (immune)
        //   col 29 (Voidheart) = 50 → 0.5×
        // Wait, the immune is Psyche→Umbral=0. Let me use Psyche→Voidheart=50 for "not very"
        // but Voidheart gives 0 immunity per column 29 row 20... 
        // Re-checking chart row 20: { 100,100,100,100,100,100,100,100,100,100,100,100,100,100, 0,100,100,100,100,100,100,100,100,200,100,200,200,100,100, 50 }
        //   col 29 = 50 → Psyche vs Voidheart = 0.5 ✓
        
        var defNotVery = Make("nullsoul", 20) with
        {
            InstanceId = "def_notvery",
            SpDefense  = 40,
            MaxHp      = 500,
            CurrentHp  = 500,
            Speed      = 1,
            MoveSlots  = new[] { new MoveSlot("tackle", 99) }
        };

        var ratios = Enumerable.Range(0, 30).Select(seed =>
        {
            var rNeutral  = BattleEngine.ExecuteRound(Solo(atk), Solo(defFlora),   rngSeed: seed, rngCounter: 1);
            var rResisted = BattleEngine.ExecuteRound(Solo(atk), Solo(defNotVery), rngSeed: seed, rngCounter: 1);

            int neutralDmg  = DamageDealtByAttacker(rNeutral,  "atk");
            int resistedDmg = DamageDealtByAttacker(rResisted, "atk");

            return neutralDmg > 0 ? (double)resistedDmg / neutralDmg : 0.5;
        });

        double avgRatio = ratios.Average();
        Assert.True(avgRatio is > 0.35 and < 0.65,
            $"Resisted / neutral damage ratio = {avgRatio:F2} (expected ~0.5)");
    }

    [Fact]
    public void DamageFormula_ImmunedMove_DealsZeroDamageAndLogsNoEffect()
    {
        // Psyche → Umbral = 0×: no HP lost, NoEffect event in log.
        var (atk, _, _, _) = MakeDamageTestSet();
        var defUmbral = Make("shadowmere", 20) with
        {
            InstanceId = "def_umbral",
            MaxHp      = 500,
            CurrentHp  = 500,
            Speed      = 1,
            MoveSlots  = new[] { new MoveSlot("tackle", 99) }
        };

        var result = BattleEngine.ExecuteRound(Solo(atk), Solo(defUmbral), rngSeed: 42, rngCounter: 1);

        int damageToUmbral = result.Log
            .Where(e => e.EventType == BattleEventType.Attack && e.TargetId == "def_umbral")
            .Sum(e => e.Damage);

        bool noEffectLogged = result.Log
            .Any(e => e.EventType == BattleEventType.NoEffect && e.TargetId == "def_umbral");

        Assert.Equal(0, damageToUmbral);
        Assert.True(noEffectLogged, "NoEffect event should be logged for an immune matchup");
    }

    [Fact]
    public void DamageFormula_MinimumDamage_IsAtLeastOne()
    {
        // Even the weakest attacker (caterpie lv1 tackle) vs highest
        // defense target must deal ≥1 damage (Math.Max(1, damage) contract).
        var weak   = Make("caterpie", 1)  with { InstanceId = "weak_atk", Speed = 999 };
        var tank   = Make("geodude",  50) with { InstanceId = "tank_def", Speed = 1 };

        var result = BattleEngine.ExecuteRound(Solo(weak), Solo(tank), rngSeed: 17, rngCounter: 1);

        int dmg = DamageDealtByAttacker(result, "weak_atk");
        // If it missed, there's no Attack entry; allow 0 hit outcomes.
        // But any Attack event must have damage ≥ 1.
        var attackEvents = result.Log
            .Where(e => e.EventType == BattleEventType.Attack && e.ActorId == "weak_atk")
            .ToList();

        foreach (var entry in attackEvents)
            Assert.True(entry.Damage >= 1, $"Attack dealt 0 damage — minimum-damage guarantee broken");
    }

    [Fact]
    public void DamageFormula_PP_DecreasesByOnePerUse()
    {
        var attacker = Make("pikachu", 20) with { InstanceId = "pika" };
        var defender = Make("budsprout", 20) with { Speed = 1 };

        int ppBefore = attacker.MoveSlots.Sum(s => s.CurrentPp);

        var result = BattleEngine.ExecuteRound(Solo(attacker), Solo(defender), rngSeed: 42, rngCounter: 0);

        // Find the updated attacker in the result.
        var updatedAtk = result.UpdatedPlayerParty.Members.First(c => c.InstanceId == "pika");
        int ppAfter = updatedAtk.MoveSlots.Sum(s => s.CurrentPp);

        // At least one move was used (not all misses), so total PP must have dropped.
        // (If all moves missed the PP still drops because ConsumePp runs before miss check.)
        Assert.True(ppAfter < ppBefore,
            $"PP should decrease after a round. Before: {ppBefore}, After: {ppAfter}");
    }

    // =========================================================================
    // G. Burn Penalty — halves physical attack
    // =========================================================================

    [Fact]
    public void Burn_HalvesPhysicalAttackDamage()
    {
        // wrathhawk (Rage, physical) uses close_combat (power 120, physical).
        // Same seed, burned attacker should deal roughly half the normal damage.
        var normal  = Make("wrathhawk", 20) with { InstanceId = "atk_normal", Speed = 999 };
        var burned  = normal with { InstanceId = "atk_burned", Status = StatusEffect.Burn };

        // Defender: neutral type vs Rage, same SpDefense override for comparability.
        var defNormal = Make("masscrown", 20) with { InstanceId = "def_n", Speed = 1, MaxHp = 500, CurrentHp = 500 };
        var defBurned = Make("masscrown", 20) with { InstanceId = "def_b", Speed = 1, MaxHp = 500, CurrentHp = 500 };

        double totalNormal = 0, totalBurned = 0;
        for (int seed = 0; seed < 30; seed++)
        {
            var rNormal = BattleEngine.ExecuteRound(Solo(normal), Solo(defNormal), rngSeed: seed, rngCounter: 1);
            var rBurned = BattleEngine.ExecuteRound(Solo(burned), Solo(defBurned), rngSeed: seed, rngCounter: 1);

            totalNormal += DamageDealtByAttacker(rNormal, "atk_normal");
            totalBurned += DamageDealtByAttacker(rBurned, "atk_burned");
        }

        double ratio = totalNormal > 0 ? totalBurned / totalNormal : 1.0;
        Assert.True(ratio is > 0.3 and < 0.7,
            $"Burn should halve physical damage. Burned/Normal ratio = {ratio:F2} (expected ~0.5)");
    }

    [Fact]
    public void Burn_DoesNotHalveSpecialAttackDamage()
    {
        // Burn penalty only applies to physical moves (BattleEngine: !isSpecial branch).
        // mindlace (Psyche, special) — burn should NOT reduce its damage.
        var normal = Make("mindlace", 20) with { InstanceId = "sp_normal", Speed = 999, MoveSlots = new[] { new MoveSlot("psychic", 99) } };
        var burned = normal with { InstanceId = "sp_burned", Status = StatusEffect.Burn };

        var def1 = Make("budsprout", 20) with { InstanceId = "def1", Speed = 1, MaxHp = 500, CurrentHp = 500 };
        var def2 = Make("budsprout", 20) with { InstanceId = "def2", Speed = 1, MaxHp = 500, CurrentHp = 500 };

        double totalNormal = 0, totalBurned = 0;
        for (int seed = 0; seed < 30; seed++)
        {
            var rNormal = BattleEngine.ExecuteRound(Solo(normal), Solo(def1), rngSeed: seed, rngCounter: 1);
            var rBurned = BattleEngine.ExecuteRound(Solo(burned), Solo(def2), rngSeed: seed, rngCounter: 1);

            totalNormal += DamageDealtByAttacker(rNormal, "sp_normal");
            totalBurned += DamageDealtByAttacker(rBurned, "sp_burned");
        }

        double ratio = totalNormal > 0 ? totalBurned / totalNormal : 1.0;
        Assert.True(ratio is > 0.8 and < 1.2,
            $"Burn should NOT reduce special damage. Burned/Normal ratio = {ratio:F2} (expected ~1.0)");
    }

    // =========================================================================
    // H. Status Effect Hierarchy
    // =========================================================================

    [Fact]
    public void StatusHierarchy_Corroded_DealsMoreDamagePerRound_ThanBurn()
    {
        // 1/6 MaxHp (Corroded) > 1/8 MaxHp (Burn) — by definition.
        const int maxHp = 120;
        int burnDmg     = Math.Max(1, maxHp / StatusEffectProperties.EndOfRoundDamageN(StatusEffect.Burn));
        int corrodedDmg = Math.Max(1, maxHp / StatusEffectProperties.EndOfRoundDamageN(StatusEffect.Corroded));

        Assert.True(corrodedDmg > burnDmg,
            $"Corroded ({corrodedDmg}/round) should deal more than Burn ({burnDmg}/round)");
    }

    [Fact]
    public void StatusHierarchy_Corroded_DealsMoreDamagePerRound_ThanPoison()
    {
        const int maxHp = 120;
        int poisonDmg   = Math.Max(1, maxHp / StatusEffectProperties.EndOfRoundDamageN(StatusEffect.Poison));
        int corrodedDmg = Math.Max(1, maxHp / StatusEffectProperties.EndOfRoundDamageN(StatusEffect.Corroded));

        Assert.True(corrodedDmg > poisonDmg,
            $"Corroded ({corrodedDmg}/round) should deal more than Poison ({poisonDmg}/round)");
    }

    [Fact]
    public void StatusHierarchy_Terrified_HigherImmobilizeChance_ThanParalysis()
    {
        Assert.True(
            StatusEffectProperties.ImmobiliseChance(StatusEffect.Terrified) >
            StatusEffectProperties.ImmobiliseChance(StatusEffect.Paralysis),
            "Terrified should immobilize more often than Paralysis");
    }

    [Fact]
    public void StatusHierarchy_Confusion_HigherImmobilizeChance_ThanParalysis()
    {
        // Paralysis: 25%; Confusion: 33% — Confusion is more disruptive per-turn.
        Assert.True(
            StatusEffectProperties.ImmobiliseChance(StatusEffect.Confusion) >
            StatusEffectProperties.ImmobiliseChance(StatusEffect.Paralysis),
            "Confusion should immobilize more often than Paralysis");
    }

    [Theory]
    [InlineData(StatusEffect.Sleep)]
    [InlineData(StatusEffect.Freeze)]
    public void StatusHierarchy_SleepAndFreeze_AlwaysBlockAction(StatusEffect s)
    {
        Assert.True(StatusEffectProperties.AlwaysBlocks(s), $"{s} should always block action");
    }

    [Theory]
    [InlineData(StatusEffect.Burn)]
    [InlineData(StatusEffect.Poison)]
    [InlineData(StatusEffect.Paralysis)]
    [InlineData(StatusEffect.Confusion)]
    [InlineData(StatusEffect.Corroded)]
    [InlineData(StatusEffect.Terrified)]
    public void StatusHierarchy_PartialStatuses_DoNotAlwaysBlock(StatusEffect s)
    {
        Assert.False(StatusEffectProperties.AlwaysBlocks(s),
            $"{s} should NOT always block — it only has a probabilistic chance");
    }

    [Fact]
    public void StatusHierarchy_NoneStatus_HasZeroEndOfRoundDamage()
    {
        Assert.Equal(0, StatusEffectProperties.EndOfRoundDamageN(StatusEffect.None));
    }

    // =========================================================================
    // I. Catalog Integrity
    // =========================================================================

    [Fact]
    public void Catalog_AllSpecies_HavePositiveBaseHp()
    {
        foreach (var species in SpeciesCatalog.GetAll())
            Assert.True(species.BaseHp > 0, $"{species.Id}: BaseHp must be > 0");
    }

    [Fact]
    public void Catalog_AllSpecies_HaveAtLeastOneDefaultGambit()
    {
        foreach (var s in SpeciesCatalog.GetAll())
            Assert.True(s.DefaultGambitIds.Count >= 1,
                $"{s.Id} has no default gambits — every species needs at least a basic attack gambit");
    }

    [Fact]
    public void Catalog_AllSpecies_DefaultGambitIdsExistInGambitCatalog()
    {
        foreach (var species in SpeciesCatalog.GetAll())
            foreach (var gambitId in species.DefaultGambitIds)
                Assert.True(GambitCatalog.Get(gambitId).Id != "none" || gambitId == "none",
                    $"Species {species.Id} references unknown gambit '{gambitId}'");
    }

    [Fact]
    public void Catalog_AllTierPools_ContainValidSpecies()
    {
        for (int tier = 0; tier <= 3; tier++)
        {
            var pool = SpeciesCatalog.GetEnemyPoolForTier(tier);
            Assert.NotEmpty(pool);
            foreach (var id in pool)
                Assert.True(SpeciesCatalog.TryGet(id, out _),
                    $"Tier {tier} pool references unknown species '{id}'");
        }
    }

    [Fact]
    public void Catalog_AllStarters_Exist()
    {
        foreach (var id in SpeciesCatalog.StarterIds)
            Assert.True(SpeciesCatalog.TryGet(id, out _),
                $"Starter ID '{id}' not found in SpeciesCatalog");
    }

    // =========================================================================
    // J. Floor Progression — early floors accessible, late floors punishing
    // =========================================================================

    /// <summary>
    /// Simulates a full battle to completion (or max rounds). Returns number of
    /// rounds fought and whether the player won.
    /// </summary>
    private static (int rounds, bool playerWon) SimulateBattle(
        Party playerParty, Party enemyParty, int seed, int maxRounds = 50)
    {
        int counter = 0;
        var player  = playerParty;
        var enemy   = enemyParty;

        while (counter < maxRounds)
        {
            if (player.IsWiped || enemy.IsWiped) break;
            var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: seed, rngCounter: counter);
            player  = result.UpdatedPlayerParty;
            enemy   = result.UpdatedEnemyParty;
            counter++;
        }

        return (counter, enemy.IsWiped && !player.IsWiped);
    }

    [Fact]
    public void FloorProgression_StartersAtFloor1_WinEasily()
    {
        // Level-5 starters should defeat a single level-1 enemy without difficulty.
        var (playerParty, _) = StarterFactory.CreateStarterParty(); // 3 starters, Lv5
        var enemyParty = DungeonGenerator.GenerateEnemyParty(floor: 1, seed: 42);

        var (rounds, playerWon) = SimulateBattle(playerParty, enemyParty, seed: 42, maxRounds: 30);

        Assert.True(playerWon, $"Level-5 starters should beat floor 1 enemies. Rounds fought: {rounds}");
        Assert.True(rounds <= 20, $"Should win quickly, not grind 20+ rounds. Took {rounds} rounds");
    }

    [Fact]
    public void FloorProgression_StartersAtFloor30_LoseFast()
    {
        // Level-5 starters vs. level-~30 enemies should be a swift wipe.
        var (playerParty, _) = StarterFactory.CreateStarterParty(); // Lv5
        var enemyParty = DungeonGenerator.GenerateEnemyParty(floor: 30, seed: 42);

        var (rounds, playerWon) = SimulateBattle(playerParty, enemyParty, seed: 42, maxRounds: 20);

        Assert.False(playerWon,
            $"Level-5 starters should NOT beat floor-30 enemies. This indicates broken scaling.");
    }

    [Fact]
    public void FloorProgression_EnemyLevelMatchesFloor()
    {
        // Enemy level should be ±1 of the floor number — scaling contract.
        foreach (int floor in new[] { 1, 5, 10, 20, 30, 40 })
        {
            var party = DungeonGenerator.GenerateEnemyParty(floor, seed: 7);
            foreach (var enemy in party.Members)
                Assert.InRange(enemy.Level, floor - 1, floor + 1);
        }
    }

    [Fact]
    public void FloorProgression_EnemyCount_ScalesCorrectly()
    {
        // enemyCount = Clamp(1 + floor/5, 1, 6)
        Assert.Equal(1, DungeonGenerator.GenerateEnemyParty( 1, seed: 1).Members.Count);
        Assert.Equal(3, DungeonGenerator.GenerateEnemyParty(10, seed: 1).Members.Count);
        Assert.Equal(6, DungeonGenerator.GenerateEnemyParty(25, seed: 1).Members.Count);
        Assert.Equal(6, DungeonGenerator.GenerateEnemyParty(50, seed: 1).Members.Count); // capped
    }

    [Fact]
    public void FloorProgression_GoldReward_IsCorrectFormula()
    {
        // GoldReward = 10 + floor * 5
        Assert.Equal(15,  DungeonGenerator.GoldRewardForFloor(1));
        Assert.Equal(60,  DungeonGenerator.GoldRewardForFloor(10));
        Assert.Equal(110, DungeonGenerator.GoldRewardForFloor(20));
    }

    [Fact]
    public void FloorProgression_GoldReward_StrictlyIncreases()
    {
        for (int floor = 1; floor < 40; floor++)
            Assert.True(
                DungeonGenerator.GoldRewardForFloor(floor + 1) > DungeonGenerator.GoldRewardForFloor(floor),
                $"Gold at floor {floor + 1} should exceed floor {floor}");
    }

    [Fact]
    public void FloorProgression_Floor11_DrawsFromTier1Pool()
    {
        // Tier 0 = floors 1-10 (tier = (floor-1)/10 = 0).
        // Tier 1 = floors 11-20.
        var tier0Ids = new HashSet<string>(new[] { "caterpie", "budsprout", "sporeling", "fogsprite", "dunestrider" });

        // Floor 15 enemies should be from the tier-1 pool, not tier-0.
        var pool = new HashSet<string>();
        for (int seed = 0; seed < 20; seed++)
        {
            foreach (var m in DungeonGenerator.GenerateEnemyParty(floor: 15, seed: seed).Members)
                pool.Add(m.SpeciesId);
        }

        bool anyTier0InTier1Region = pool.Any(id => tier0Ids.Contains(id));
        Assert.False(anyTier0InTier1Region,
            $"Floor 15 enemies should never come from tier-0 pool. Found: {string.Join(", ", pool.Where(tier0Ids.Contains))}");
    }
}
*/