using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Evaluators;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Xunit;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the IConditionEvaluatorRegistry system (scalability wall #4a).
///
/// Coverage:
///   A – Registry integrity: 3 built-in evaluators, CanEvaluate
///   B – AlwaysEvaluator: always true regardless of state
///   C – SelfHpBelowPercentEvaluator: threshold math
///   D – TargetHasStatusEvaluator: null target / no filter / match / mismatch
///   E – Custom evaluator injection: new condition type wired in without changing BattleEngine
///   F – Unknown type falls back to false safely (no throw)
///   G – BattleEngine integration: condition blocks gambit correctly via registry
/// </summary>
public sealed class ConditionEvaluatorRegistryTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly IConditionEvaluatorRegistry DefaultCEV =
        PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>();

    private static CreatureInstance Make(string speciesId, int hp, int max,
        StatusEffect status = StatusEffect.None)
    {
        var c = StarterFactory.CreateCreature(speciesId, SC, GC);
        return c with { CurrentHp = hp, MaxHp = max, Status = status };
    }

    // ── A: Registry integrity ─────────────────────────────────────────────────

    [Fact]
    public void BuiltIn_RegistersThreeEvaluators()
        => Assert.Equal(6, BuiltInConditionEvaluators.All.Count);

    [Theory]
    [InlineData(GambitConditionType.Always)]
    [InlineData(GambitConditionType.SelfHpBelowPercent)]
    [InlineData(GambitConditionType.TargetHasStatus)]
    [InlineData(GambitConditionType.EnemyNear)]
    [InlineData(GambitConditionType.EnemyFar)]
    [InlineData(GambitConditionType.EnemyAtDistance)]
    public void CanEvaluate_BuiltInType_ReturnsTrue(GambitConditionType type)
        => Assert.True(DefaultCEV.CanEvaluate(type));

    [Fact]
    public void DefaultRegistry_AccessibleOnPocklingGameLogic()
        => Assert.NotNull(PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>());

    // ── B: AlwaysEvaluator ────────────────────────────────────────────────────

    [Fact]
    public void Always_NullTarget_ReturnsTrue()
    {
        var actor   = Make("embrix", 10, 100);
        var clause  = new GambitCondition(GambitConditionType.Always);
        Assert.True(new AlwaysEvaluator().Evaluate(clause, actor, null));
    }

    [Fact]
    public void Always_FullHpActor_ReturnsTrue()
    {
        var actor  = Make("embrix", 100, 100);
        var clause = new GambitCondition(GambitConditionType.Always);
        Assert.True(DefaultCEV.Evaluate(clause, actor, null));
    }

    // ── C: SelfHpBelowPercent ─────────────────────────────────────────────────

    [Theory]
    [InlineData(30, 100, 50, true)]   // 30/100 < 50% → true
    [InlineData(50, 100, 50, false)]  // 50/100 = 50% → not strictly below → false
    [InlineData(49, 100, 50, true)]   // 49/100 < 50% → true
    [InlineData(1,  100, 1, false)]   // 1/100 not < 1% (boundary) → false
    public void SelfHpBelowPercent_ThresholdMath(int hp, int max, int pct, bool expected)
    {
        var actor  = Make("embrix", hp, max);
        var clause = new GambitCondition(GambitConditionType.SelfHpBelowPercent, Percent: pct);
        Assert.Equal(expected, DefaultCEV.Evaluate(clause, actor, null));
    }

    // ── D: TargetHasStatus ────────────────────────────────────────────────────

    [Fact]
    public void TargetHasStatus_NullTarget_ReturnsFalse()
    {
        var actor  = Make("embrix", 100, 100);
        var clause = new GambitCondition(GambitConditionType.TargetHasStatus,
            StatusFilter: StatusEffect.Burn);
        Assert.False(DefaultCEV.Evaluate(clause, actor, null));
    }

    [Fact]
    public void TargetHasStatus_NoFilter_ReturnsFalse()
    {
        var actor  = Make("embrix",  100, 100);
        var target = Make("frostmaw", 80, 100, StatusEffect.Burn);
        var clause = new GambitCondition(GambitConditionType.TargetHasStatus);
        Assert.False(DefaultCEV.Evaluate(clause, actor, target));
    }

    [Fact]
    public void TargetHasStatus_MatchingStatus_ReturnsTrue()
    {
        var actor  = Make("embrix",  100, 100);
        var target = Make("frostmaw", 80, 100, StatusEffect.Burn);
        var clause = new GambitCondition(GambitConditionType.TargetHasStatus,
            StatusFilter: StatusEffect.Burn);
        Assert.True(DefaultCEV.Evaluate(clause, actor, target));
    }

    [Fact]
    public void TargetHasStatus_WrongStatus_ReturnsFalse()
    {
        var actor  = Make("embrix",  100, 100);
        var target = Make("frostmaw", 80, 100, StatusEffect.Poison);
        var clause = new GambitCondition(GambitConditionType.TargetHasStatus,
            StatusFilter: StatusEffect.Burn);
        Assert.False(DefaultCEV.Evaluate(clause, actor, target));
    }

    // ── E: Custom evaluator injection ─────────────────────────────────────────

    // A custom "always-false" condition evaluator to prove extensibility.
    private sealed class AlwaysFalseEvaluator : IConditionEvaluator
    {
        public GambitConditionType ConditionType => GambitConditionType.Always; // shadows built-in
        public bool Evaluate(GambitCondition condition, CreatureInstance actor, CreatureInstance? target,
            IReadOnlyDictionary<string, GridPos>? combatPositions = null) => false;
    }

    [Fact]
    public void CustomEvaluator_CanOverrideBuiltIn_WithoutChangingBattleEngine()
    {
        // Replace "Always" with a custom always-false evaluator.
        var mixed = BuiltInConditionEvaluators.All
            .Where(e => e.ConditionType != GambitConditionType.Always)
            .Append(new AlwaysFalseEvaluator());
        var registry = new ConditionEvaluatorRegistry(mixed);

        var actor  = Make("embrix", 100, 100);
        var clause = new GambitCondition(GambitConditionType.Always);

        Assert.False(registry.Evaluate(clause, actor, null),
            "Custom Always-false evaluator should have overridden the built-in.");
    }

    // ── F: Unknown type falls back to false ───────────────────────────────────

    [Fact]
    public void UnknownConditionType_ReturnsFalse_DoesNotThrow()
    {
        var partial = new ConditionEvaluatorRegistry(new IConditionEvaluator[]
        {
            new AlwaysEvaluator(),
        });
        var actor  = Make("embrix", 100, 100);
        var clause = new GambitCondition(GambitConditionType.TargetHasStatus); // not registered

        Assert.False(partial.Evaluate(clause, actor, null));
    }

    // ── G: BattleEngine integration ───────────────────────────────────────────

    [Fact]
    public void BattleEngine_UsesConditionRegistry_BlocksGambitWhenConditionFails()
    {
        // embrix has burn_chase (TargetHasStatus=Burn on target) — against a non-burned target
        // the gambit should not fire, so no "burn_chase" move id in the log.
        var embrix   = StarterFactory.CreateCreature("embrix", SC, GC);
        var frostmaw = StarterFactory.CreateCreature("frostmaw", SC, GC); // no status

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { embrix }),
            Party.FromMembers(new[] { frostmaw }),
            rngSeed: 0, rngCounter: 0);

        Assert.DoesNotContain(result.Log, e => e.MoveId == "burn_chase");
    }

    [Fact]
    public void BattleEngine_UsesConditionRegistry_FiresGambitWhenConditionPasses()
    {
        var embrix   = StarterFactory.CreateCreature("embrix", SC, GC);
        var frostmaw = StarterFactory.CreateCreature("frostmaw", SC, GC) with
        {
            Status = StatusEffect.Burn  // burn_chase requires this
        };

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { embrix }),
            Party.FromMembers(new[] { frostmaw }),
            rngSeed: 0, rngCounter: 0);

        Assert.Contains(result.Log, e => e.MoveId == "burn_chase");
    }
}
