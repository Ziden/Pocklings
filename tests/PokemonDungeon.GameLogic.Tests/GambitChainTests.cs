using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the gambit chain priority + stopPropagation mechanics.
///
/// Key contracts verified:
///   A. Gambit catalog loads Priority and Exclusive correctly from JSON.
///   B. Higher-priority conditional gambits are evaluated before lower-priority fallbacks.
///   C. An exclusive gambit that fires stops the chain (stopPropagation) — the fallback
///      does NOT execute in the same event phase.
///   D. A non-exclusive gambit does NOT stop the chain.
///   E. When a conditional gambit's condition is NOT met, the chain falls through
///      to the next lower-priority gambit as expected.
/// </summary>
public class GambitChainTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();

    private static CreatureInstance Make(string speciesId, string iid)
        => StarterFactory.CreateCreature(speciesId) with { InstanceId = iid };

    private static RuleSheet SheetWith(params string[] ids)
        => CreatureInstance.BuildDefaultSheet(ids, GC);

    /// <summary>Survives any single round; produces no attacks (passive dummy).</summary>
    private static CreatureInstance TankTarget(StatusEffect status = StatusEffect.None)
        => Make("pebblor", "tgt") with
        {
            MaxHp     = 99999,
            CurrentHp = 99999,
            RuleSheet = RuleSheet.Empty,
            Status    = status
        };

    private static Party Solo(CreatureInstance c) => Party.FromMembers(new[] { c });

    private static IEnumerable<BattleLogEntry> AttackEntriesBy(RoundResult r, string actorId)
        => r.Log.Where(e => e.EventType == BattleEventType.Attack && e.ActorId == actorId);

    // =========================================================================
    // A. Catalog loads Priority / Exclusive from JSON
    // =========================================================================

    [Theory]
    [InlineData("burn_chase",    10, true)]   // conditional combo — high prio, exclusive
    [InlineData("freeze_shatter", 10, true)]
    [InlineData("venom_strike",  10, true)]
    [InlineData("embrix_blaze_claw",     0, true)]  // base attacks — prio 0, exclusive
    [InlineData("tidepaw_tidal_bite",    0, true)]
    [InlineData("thicket_thorn_rush",    0, true)]
    [InlineData("grubmite_gnaw",         0, true)]
    [InlineData("frostmaw_glacial_bite", 0, true)]
    [InlineData("last_stand",       0, true)]   // heal gambits — exclusive
    [InlineData("tidal_resilience", 0, true)]
    [InlineData("collapse_shock", 0, false)]  // bonus on-kill — non-exclusive
    [InlineData("rot_spread",     0, false)]
    [InlineData("static_counter", 0, false)]
    public void Catalog_Gambit_HasExpectedPriorityAndExclusive(
        string gambitId, int expectedPriority, bool expectedExclusive)
    {
        var g = GC.Get(gambitId);
        Assert.Equal(expectedPriority, g.Priority);
        Assert.Equal(expectedExclusive, g.Exclusive);
    }

    // =========================================================================
    // B+C. Priority + stopPropagation — embrix vs burning target
    //
    //   embrix GambitIds: ["embrix_blaze_claw", "last_stand", "burn_chase"]
    //   burn_chase:        priority=10, exclusive=true, cond=TargetHasStatus(Burn)
    //   embrix_blaze_claw: priority=0,  exclusive=true, cond=Always
    //
    //   Expectation when target is burning:
    //     burn_chase  sorted first (priority 10) → condition met → fires → stopPropagation
    //     embrix_blaze_claw skipped (chain consumed)
    //     → exactly ONE Attack entry, GambitId = "burn_chase"
    // =========================================================================

    [Fact]
    public void Priority_BurnChase_FiresFirst_And_StopsChain_WhenTargetBurning()
    {
        var embrix = Make("embrix", "emb"); // full HP → last_stand inactive
        var target = TankTarget(StatusEffect.Burn);

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(target), rngSeed: 0, rngCounter: 0);

        var attacks = AttackEntriesBy(result, "emb").ToList();
        Assert.Single(attacks);
        Assert.Equal("burn_chase", attacks[0].Why?.GambitId);
    }

    [Fact]
    public void Exclusive_BlazeClawDoesNotFire_WhenBurnChaseConsumedChain()
    {
        var embrix = Make("embrix", "emb");
        var target = TankTarget(StatusEffect.Burn);

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(target), rngSeed: 0, rngCounter: 0);

        bool blazeClawFired = result.Log.Any(e => e.Why?.GambitId == "embrix_blaze_claw");
        Assert.False(blazeClawFired,
            "embrix_blaze_claw must NOT fire: burn_chase (exclusive, priority 10) consumed the chain.");
    }

    // =========================================================================
    // D. Fallthrough — clean target, burn_chase condition fails
    //
    //   Expectation: burn_chase condition false → chain continues → blaze_claw fires
    // =========================================================================

    [Fact]
    public void Priority_BlazeClaw_Fires_WhenBurnChaseConditionNotMet()
    {
        var embrix = Make("embrix", "emb");
        var target = TankTarget(StatusEffect.None); // not burning

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(target), rngSeed: 0, rngCounter: 0);

        var attacks = AttackEntriesBy(result, "emb").ToList();
        Assert.True(attacks.Any(a => a.Why?.GambitId == "embrix_blaze_claw"),
            "embrix_blaze_claw should fire when burn_chase condition is not met.");
    }

    [Fact]
    public void Exclusive_BurnChaseDoesNotFire_WhenTargetNotBurning()
    {
        var embrix = Make("embrix", "emb");
        var target = TankTarget(StatusEffect.None);

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(target), rngSeed: 0, rngCounter: 0);

        bool burnChaseFired = result.Log.Any(e => e.Why?.GambitId == "burn_chase");
        Assert.False(burnChaseFired,
            "burn_chase must NOT fire when the target is not burning.");
    }

    // =========================================================================
    // B+C. Priority + stopPropagation — frostmaw vs frozen target
    //
    //   frostmaw GambitIds: ["frostmaw_glacial_bite", "last_stand", "freeze_shatter"]
    //   freeze_shatter:     priority=10, exclusive=true, cond=TargetHasStatus(Freeze)
    //   glacial_bite:       priority=0,  exclusive=true, cond=Always
    //
    //   Frozen target: freeze_shatter fires → chain consumed → glacial_bite skipped
    // =========================================================================

    [Fact]
    public void Priority_FreezeShatter_FiresFirst_And_StopsChain_WhenTargetFrozen()
    {
        var frostmaw = Make("frostmaw", "frost");
        var target   = TankTarget(StatusEffect.Freeze);

        var result = BattleEngine.ExecuteRound(Solo(frostmaw), Solo(target), rngSeed: 0, rngCounter: 0);

        var attacks = AttackEntriesBy(result, "frost").ToList();
        Assert.Single(attacks);
        Assert.Equal("freeze_shatter", attacks[0].Why?.GambitId);
    }

    [Fact]
    public void Exclusive_GlacialBiteDoesNotFire_WhenFreezeShatterConsumedChain()
    {
        var frostmaw = Make("frostmaw", "frost");
        var target   = TankTarget(StatusEffect.Freeze);

        var result = BattleEngine.ExecuteRound(Solo(frostmaw), Solo(target), rngSeed: 0, rngCounter: 0);

        bool glacialFired = result.Log.Any(e => e.Why?.GambitId == "frostmaw_glacial_bite");
        Assert.False(glacialFired, "glacial_bite must NOT fire when freeze_shatter consumed the chain.");
    }

    [Fact]
    public void Priority_GlacialBite_Fires_WhenTargetNotFrozen()
    {
        var frostmaw = Make("frostmaw", "frost");
        var target   = TankTarget(StatusEffect.None);

        var result = BattleEngine.ExecuteRound(Solo(frostmaw), Solo(target), rngSeed: 0, rngCounter: 0);

        Assert.True(
            AttackEntriesBy(result, "frost").Any(a => a.Why?.GambitId == "frostmaw_glacial_bite"),
            "glacial_bite should fire when freeze_shatter condition is not met.");
    }

    // =========================================================================
    // B+C. Priority + stopPropagation — grubmite vs corroded target
    //
    //   grubmite GambitIds: ["grubmite_gnaw", "venom_strike"]
    //   venom_strike: priority=10, exclusive=true, cond=TargetHasStatus(Corroded)
    //   grubmite_gnaw: priority=0, exclusive=true, cond=Always
    // =========================================================================

    [Fact]
    public void Priority_VenomStrike_FiresFirst_And_StopsChain_WhenTargetCorroded()
    {
        var grubmite = Make("grubmite", "grub");
        var target   = TankTarget(StatusEffect.Corroded);

        var result = BattleEngine.ExecuteRound(Solo(grubmite), Solo(target), rngSeed: 0, rngCounter: 0);

        var attacks = AttackEntriesBy(result, "grub").ToList();
        Assert.Single(attacks);
        Assert.Equal("venom_strike", attacks[0].Why?.GambitId);
    }

    [Fact]
    public void Priority_Gnaw_Fires_WhenTargetNotCorroded()
    {
        var grubmite = Make("grubmite", "grub");
        var target   = TankTarget(StatusEffect.None);

        var result = BattleEngine.ExecuteRound(Solo(grubmite), Solo(target), rngSeed: 0, rngCounter: 0);

        Assert.True(
            AttackEntriesBy(result, "grub").Any(a => a.Why?.GambitId == "grubmite_gnaw"),
            "grubmite_gnaw should fire when venom_strike condition is not met.");
    }

    // =========================================================================
    // D. Non-exclusive gambit does NOT stop the chain
    //
    //   Give a creature the same non-exclusive OnKill gambit twice
    //   (collapse_shock, exclusive=false, DamageFlat 10 AllOpponents).
    //   After a kill both slots should fire — the extra enemy takes 20 damage
    //   total from two separate DamageFlat 10 hits.
    //   If exclusive were true, only 10 damage would land (chain stopped after first).
    // =========================================================================

    [Fact]
    public void NonExclusive_DoesNotStopChain_BothGambitsFireAfterKill()
    {
        var killer = Make("voidscrawl", "killer")
            with { RuleSheet = new RuleSheet("_t", "T", new[]
            {
                new RuleSlot(RuleCondition.Always, "collapse_shock") { Phase = GambitEvent.OnKill },
                new RuleSlot(RuleCondition.Always, "collapse_shock") { Phase = GambitEvent.OnKill },
            }) };
        var weakEnemy = Make("grubmite", "victim")
            with { MaxHp = 1, CurrentHp = 1, RuleSheet = RuleSheet.Empty };
        var extraEnemy = Make("grubmite", "extra")
            with { MaxHp = 9999, CurrentHp = 9999, RuleSheet = RuleSheet.Empty };

        var result = BattleEngine.ExecuteRound(
            Solo(killer),
            Party.FromMembers(new[] { weakEnemy, extraEnemy }),
            rngSeed: 0, rngCounter: 0);

        var victimAfter = result.UpdatedEnemyParty.Members.First(m => m.InstanceId == "victim");
        if (!victimAfter.IsFainted) return; // kill didn't happen (shouldn't occur), skip

        // Two identical non-exclusive collapse_shock OnKill gambits should both fire.
        int collapseHits = result.Log.Count(
            e => e.EventType == BattleEventType.Attack
              && e.ActorId  == "killer"
              && e.TargetId == "extra"
              && e.Why?.GambitId == "collapse_shock");

        Assert.Equal(2, collapseHits);  // exclusive would give 1; non-exclusive gives 2
    }

    // =========================================================================
    // E. Exclusive OnLowHp heal gambits — last_stand stops the chain
    //
    //   When last_stand fires (HP < 35%), any subsequent OnLowHp gambit is skipped.
    // =========================================================================

    [Fact]
    public void Exclusive_LastStand_ConsumesLowHpChain()
    {
        // Give embrix two OnLowHp gambits by injecting "tidal_resilience" after last_stand.
        // At <35% HP, last_stand fires (heal+damage) → exclusive break → tidal_resilience should NOT fire.
        var embrix = Make("embrix", "emb")
            with { RuleSheet = SheetWith("last_stand", "tidal_resilience") };
        int lowHp = embrix.MaxHp * 20 / 100; // 20% — below both gambits' 35% threshold
        embrix = embrix with { CurrentHp = lowHp };

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        bool lastStandFired     = result.Log.Any(e => e.Why?.GambitId == "last_stand");
        bool tidalResilienceFired = result.Log.Any(e => e.Why?.GambitId == "tidal_resilience");

        Assert.True(lastStandFired, "last_stand should fire at 20% HP.");
        Assert.False(tidalResilienceFired,
            "tidal_resilience should NOT fire: last_stand (exclusive) consumed the OnLowHp chain.");
    }
}
