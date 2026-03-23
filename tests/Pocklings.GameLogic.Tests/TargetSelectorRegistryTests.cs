using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Selectors;
using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Xunit;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the ITargetSelectorRegistry system (scalability wall #4b).
///
/// Coverage:
///   A – Registry integrity: 7 built-in selectors, CanResolve for all GambitEffectTarget values
///   B – SelfSelector: actor's slot in AllyIndices, no OpponentIndices
///   C – SingleTargetSelector: DefaultTargetIndex when live; empty when fainted
///   D – AllOpponentsSelector: all live opponents, skips fainted
///   E – AllAlliesSelector: all live allies including actor's slot
///   F – LowestHpAllySelector: lowest HP-ratio ally wins
///   G – RandomEnemySelector: deterministic pick from live set (seeded)
///   H – HighestHpEnemySelector: highest absolute HP among live opponents
///   I – Unknown target returns TargetResolution.Empty (no throw)
///   J – Custom selector injected: new GambitEffectTarget without touching engine
///   K – BattleEngine integration: AllOpponents damages both enemies in 1v2
///   L – BattleEngine integration: HealFlat(AllAllies) heals all living allies
/// </summary>
public sealed class TargetSelectorRegistryTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly ITargetSelectorRegistry DefaultTSR =
        PocklingGameLogic.Default.Get<ITargetSelectorRegistry>();

    // ── helpers ──────────────────────────────────────────────────────────────

    private static CreatureInstance Make(string speciesId, int hp, int max)
    {
        var c = StarterFactory.CreateCreature(speciesId, SC, GC);
        return c with { CurrentHp = hp, MaxHp = max };
    }

    private static TargetSelectorContext Ctx(
        CreatureInstance actor,
        IReadOnlyList<CreatureInstance> allies,
        int actorIndex,
        IReadOnlyList<CreatureInstance> opponents,
        int defaultTargetIndex = 0,
        int seed = 42)
        => new()
        {
            Actor              = actor,
            Allies             = allies,
            ActorIndex         = actorIndex,
            Opponents          = opponents,
            DefaultTargetIndex = defaultTargetIndex,
            Rng                = new DeterministicRng(seed, 0),
        };

    // ── A: Registry integrity ─────────────────────────────────────────────────

    [Fact]
    public void BuiltIn_RegistersSevenSelectors()
        => Assert.Equal(7, BuiltInTargetSelectors.All.Count);

    [Theory]
    [InlineData(GambitEffectTarget.Self)]
    [InlineData(GambitEffectTarget.Target)]
    [InlineData(GambitEffectTarget.AllOpponents)]
    [InlineData(GambitEffectTarget.AllAllies)]
    [InlineData(GambitEffectTarget.LowestHpAlly)]
    [InlineData(GambitEffectTarget.RandomEnemy)]
    [InlineData(GambitEffectTarget.HighestHpEnemy)]
    public void CanResolve_AllBuiltInTargets_ReturnsTrue(GambitEffectTarget target)
        => Assert.True(DefaultTSR.CanResolve(target));

    [Fact]
    public void DefaultRegistry_AccessibleOnPocklingGameLogic()
        => Assert.NotNull(PocklingGameLogic.Default.Get<ITargetSelectorRegistry>());

    // ── B: SelfSelector ──────────────────────────────────────────────────────

    [Fact]
    public void Self_ReturnsActorIndexInAllyIndices()
    {
        var actor  = Make("embrix", 80, 100);
        var ally2  = Make("frostmaw", 100, 100);
        var allies = new[] { actor, ally2 };
        var ctx    = Ctx(actor, allies, actorIndex: 0, opponents: Array.Empty<CreatureInstance>());

        var res = new SelfSelector().Resolve(ctx);

        Assert.Equal(new[] { 0 }, res.AllyIndices);
        Assert.Empty(res.OpponentIndices);
    }

    [Fact]
    public void Self_WhenActorIsNotAtIndex0_ReturnsCorrectSlot()
    {
        var a0    = Make("grubmite", 100, 100);
        var actor = Make("embrix",    80, 100);
        var allies = new[] { a0, actor };
        var ctx    = Ctx(actor, allies, actorIndex: 1, opponents: Array.Empty<CreatureInstance>());

        var res = new SelfSelector().Resolve(ctx);

        Assert.Equal(new[] { 1 }, res.AllyIndices);
    }

    // ── C: SingleTargetSelector ──────────────────────────────────────────────

    [Fact]
    public void Target_LiveDefault_ReturnsDefaultIndex()
    {
        var actor = Make("embrix", 100, 100);
        var opp   = Make("frostmaw", 80, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { opp }, defaultTargetIndex: 0);

        var res = new SingleTargetSelector().Resolve(ctx);

        Assert.Equal(new[] { 0 }, res.OpponentIndices);
        Assert.Empty(res.AllyIndices);
    }

    [Fact]
    public void Target_FaintedDefault_ReturnsEmpty()
    {
        var actor = Make("embrix", 100, 100);
        var opp   = Make("frostmaw", 0, 100); // fainted
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { opp }, defaultTargetIndex: 0);

        var res = new SingleTargetSelector().Resolve(ctx);

        Assert.Empty(res.OpponentIndices);
    }

    // ── D: AllOpponentsSelector ───────────────────────────────────────────────

    [Fact]
    public void AllOpponents_TwoLive_ReturnsBothIndices()
    {
        var actor = Make("embrix",  100, 100);
        var o1    = Make("frostmaw", 80 , 100);
        var o2    = Make("grubmite", 60 , 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { o1, o2 });

        var res = new AllOpponentsSelector().Resolve(ctx);

        Assert.Equal(new[] { 0, 1 }, res.OpponentIndices.OrderBy(i => i).ToArray());
        Assert.Empty(res.AllyIndices);
    }

    [Fact]
    public void AllOpponents_OneFainted_SkipsFainted()
    {
        var actor = Make("embrix",  100, 100);
        var o1    = Make("frostmaw",  0, 100); // fainted
        var o2    = Make("grubmite", 60, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { o1, o2 });

        var res = new AllOpponentsSelector().Resolve(ctx);

        Assert.Equal(new[] { 1 }, res.OpponentIndices.ToArray());
    }

    // ── E: AllAlliesSelector ─────────────────────────────────────────────────

    [Fact]
    public void AllAllies_TwoLive_ReturnsBothIncludingActor()
    {
        var actor = Make("embrix",   80, 100);
        var ally2 = Make("frostmaw", 90, 100);
        var ctx   = Ctx(actor, new[] { actor, ally2 }, 0, Array.Empty<CreatureInstance>());

        var res = new AllAlliesSelector().Resolve(ctx);

        Assert.Equal(new[] { 0, 1 }, res.AllyIndices.OrderBy(i => i).ToArray());
        Assert.Empty(res.OpponentIndices);
    }

    [Fact]
    public void AllAllies_OneAllyFainted_SkipsFainted()
    {
        var actor = Make("embrix",   80, 100);
        var dead  = Make("grubmite",  0, 100); // fainted
        var ctx   = Ctx(actor, new[] { actor, dead }, 0, Array.Empty<CreatureInstance>());

        var res = new AllAlliesSelector().Resolve(ctx);

        Assert.Equal(new[] { 0 }, res.AllyIndices.ToArray());
    }

    // ── F: LowestHpAllySelector ──────────────────────────────────────────────

    [Fact]
    public void LowestHpAlly_PicksLowestRatio()
    {
        var actor     = Make("embrix",   30, 100); // 30%
        var healthier = Make("frostmaw", 80, 100); // 80%
        var ctx = Ctx(actor, new[] { actor, healthier }, 0, Array.Empty<CreatureInstance>());

        var res = new LowestHpAllySelector().Resolve(ctx);

        Assert.Equal(new[] { 0 }, res.AllyIndices.ToArray()); // actor is lowest
    }

    [Fact]
    public void LowestHpAlly_AllFainted_ReturnsEmpty()
    {
        var a1  = Make("embrix",  0, 100);
        var ctx = Ctx(a1, new[] { a1 }, 0, Array.Empty<CreatureInstance>());

        var res = new LowestHpAllySelector().Resolve(ctx);

        Assert.Empty(res.AllyIndices);
    }

    // ── G: RandomEnemySelector ───────────────────────────────────────────────

    [Fact]
    public void RandomEnemy_ReturnsOneOfTheLiveOpponents()
    {
        var actor = Make("embrix",  100, 100);
        var o1    = Make("frostmaw", 80, 100);
        var o2    = Make("grubmite", 60, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { o1, o2 }, seed: 1);

        var res = new RandomEnemySelector().Resolve(ctx);

        Assert.Single(res.OpponentIndices);
        Assert.Contains(res.OpponentIndices[0], new[] { 0, 1 });
    }

    [Fact]
    public void RandomEnemy_AllFainted_ReturnsEmpty()
    {
        var actor = Make("embrix", 100, 100);
        var opp   = Make("frostmaw",  0, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { opp });

        var res = new RandomEnemySelector().Resolve(ctx);

        Assert.Empty(res.OpponentIndices);
    }

    [Fact]
    public void RandomEnemy_SingleOpponent_AlwaysPicksIt()
    {
        var actor = Make("embrix",   100, 100);
        var opp   = Make("frostmaw",  80, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { opp });

        var res = new RandomEnemySelector().Resolve(ctx);

        Assert.Equal(new[] { 0 }, res.OpponentIndices.ToArray());
    }

    // ── H: HighestHpEnemySelector ─────────────────────────────────────────────

    [Fact]
    public void HighestHpEnemy_PicksHighestAbsoluteHp()
    {
        var actor    = Make("embrix",  100, 100);
        var lowHp    = Make("frostmaw", 20, 100);
        var highHp   = Make("grubmite", 90, 100);
        var ctx      = Ctx(actor, new[] { actor }, 0, new[] { lowHp, highHp });

        var res = new HighestHpEnemySelector().Resolve(ctx);

        Assert.Equal(new[] { 1 }, res.OpponentIndices.ToArray()); // grubmite is index 1
    }

    [Fact]
    public void HighestHpEnemy_FaintedAreSkipped()
    {
        var actor  = Make("embrix",   100, 100);
        var dead   = Make("frostmaw",   0, 100);
        var alive  = Make("grubmite",  50, 100);
        var ctx    = Ctx(actor, new[] { actor }, 0, new[] { dead, alive });

        var res = new HighestHpEnemySelector().Resolve(ctx);

        Assert.Equal(new[] { 1 }, res.OpponentIndices.ToArray());
    }

    // ── I: Unknown target returns empty ──────────────────────────────────────

    [Fact]
    public void UnknownTarget_ReturnsEmpty_DoesNotThrow()
    {
        var partial  = new TargetSelectorRegistry(new ITargetSelector[] { new SelfSelector() });
        var actor    = Make("embrix", 100, 100);
        var opp      = Make("frostmaw", 80, 100);
        var ctx      = Ctx(actor, new[] { actor }, 0, new[] { opp });

        var res = partial.Resolve(GambitEffectTarget.RandomEnemy, ctx);

        Assert.Empty(res.OpponentIndices);
        Assert.Empty(res.AllyIndices);
    }

    // ── J: Custom selector injection ─────────────────────────────────────────

    /// <summary>Always picks the last live opponent (custom strategy).</summary>
    private sealed class LastEnemySelector : ITargetSelector
    {
        public static int ResolveCount { get; private set; }
        public GambitEffectTarget Target => GambitEffectTarget.HighestHpEnemy; // overrides built-in

        public TargetResolution Resolve(TargetSelectorContext ctx)
        {
            ResolveCount++;
            for (int i = ctx.Opponents.Count - 1; i >= 0; i--)
            {
                if (!ctx.Opponents[i].IsFainted)
                    return new(new[] { i }, Array.Empty<int>());
            }
            return TargetResolution.Empty;
        }
    }

    [Fact]
    public void CustomSelector_Injected_OverridesBuiltIn_WithoutEngineChanges()
    {
        LastEnemySelector.ResolveCount.ToString(); // reset state reference
        var custom = BuiltInTargetSelectors.All
            .Where(s => s.Target != GambitEffectTarget.HighestHpEnemy)
            .Append(new LastEnemySelector());
        var registry = new TargetSelectorRegistry(custom);

        var actor = Make("embrix",   100, 100);
        var o1    = Make("frostmaw",  80, 100);
        var o2    = Make("grubmite",  60, 100);
        var ctx   = Ctx(actor, new[] { actor }, 0, new[] { o1, o2 });

        var res = registry.Resolve(GambitEffectTarget.HighestHpEnemy, ctx);

        // Custom "last enemy" selector should pick index 1 (last), not index 0 (highest HP).
        Assert.Equal(new[] { 1 }, res.OpponentIndices.ToArray());
    }

    // ── K: BattleEngine integration: AllOpponents ─────────────────────────────

    [Fact]
    public void BattleEngine_AllOpponentsDamage_HitsBothEnemiesIn1v2Round()
    {
        // embrix's "embrix_blaze_nova" or equivalent — use a custom gambit with AllOpponents
        var customGambit = new GambitDefinition(
            Id: "test_aoe",
            Name: "Test AoE",
            Description: "Hits all opponents",
            Event: GambitEvent.OnAttack,
            Condition: new GambitCondition(GambitConditionType.Always),
            Effects: new[]
            {
                new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.AllOpponents, Value: 10)
            })
        { Priority = 100, Exclusive = true };

        var attacker = StarterFactory.CreateCreature("embrix", SC, GC)
            with { RuleSheet = new RuleSheet("_t", "T", new[] { new RuleSlot(RuleCondition.Always, "test_aoe") { Phase = GambitEvent.OnAttack } }) };
        var enemy1  = StarterFactory.CreateCreature("frostmaw", SC, GC)
            with { InstanceId = "e1", MaxHp = 200, CurrentHp = 200 };
        var enemy2  = StarterFactory.CreateCreature("grubmite", SC, GC)
            with { InstanceId = "e2", MaxHp = 200, CurrentHp = 200 };

        var allGambits = GC.GetAll().Append(customGambit).ToList();
        var catalog    = new GambitCatalog(allGambits);

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { attacker }),
            Party.FromMembers(new[] { enemy1, enemy2 }),
            rngSeed: 0, rngCounter: 0,
            catalog,
            PocklingGameLogic.Default.Get<IEffectHandlerRegistry>(),
            PocklingGameLogic.Default.Get<ITurnPhaseRegistry>(),
            PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>(),
            PocklingGameLogic.Default.Get<ITargetSelectorRegistry>());

        // Both enemies should have received an Attack log entry.
        var attackLogs = result.Log.Where(e => e.EventType == BattleEventType.Attack).ToList();
        Assert.Contains(attackLogs, e => e.TargetId == "e1");
        Assert.Contains(attackLogs, e => e.TargetId == "e2");
    }

    // ── L: BattleEngine integration: AllAllies heal ───────────────────────────

    [Fact]
    public void BattleEngine_HealFlat_AllAllies_HealsAllLivingAllies()
    {
        var aoeHeal = new GambitDefinition(
            Id: "test_group_heal",
            Name: "Group Heal",
            Description: "Heals all allies",
            Event: GambitEvent.OnTurnStart,
            Condition: new GambitCondition(GambitConditionType.Always),
            Effects: new[]
            {
                new GambitEffect(GambitEffectType.HealFlat, GambitEffectTarget.AllAllies, Value: 30)
            })
        { Priority = 100, Exclusive = true };

        var damaged1 = StarterFactory.CreateCreature("embrix", SC, GC)
            with { InstanceId = "p1", MaxHp = 100, CurrentHp = 50,
                   RuleSheet = new RuleSheet("_t", "T", new[] { new RuleSlot(RuleCondition.Always, "test_group_heal") { Phase = GambitEvent.OnTurnStart } }) };
        var damaged2 = StarterFactory.CreateCreature("embrix", SC, GC)
            with { InstanceId = "p2", MaxHp = 100, CurrentHp = 40 };

        var allGambits = GC.GetAll().Append(aoeHeal).ToList();
        var catalog    = new GambitCatalog(allGambits);

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { damaged1, damaged2 }),
            Party.FromMembers(new[] { StarterFactory.CreateCreature("frostmaw", SC, GC) }),
            rngSeed: 42, rngCounter: 0,
            catalog,
            PocklingGameLogic.Default.Get<IEffectHandlerRegistry>(),
            PocklingGameLogic.Default.Get<ITurnPhaseRegistry>(),
            PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>(),
            PocklingGameLogic.Default.Get<ITargetSelectorRegistry>());

        // Both p1 and p2 should have healed (StatusApplied with Heal flag in log).
        var heals = result.Log
            .Where(e => e.EventType == BattleEventType.StatusApplied
                        && (e.HitFlags & BattleHitFlags.Heal) != 0)
            .ToList();
        Assert.Contains(heals, e => e.ActorId == "p1");
        Assert.Contains(heals, e => e.ActorId == "p2");
    }
}
