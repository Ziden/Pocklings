using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Xunit;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the IEffectHandlerRegistry dispatch system (scalability wall #1).
///
/// Coverage:
///   A – Registry integrity (all built-in types, CanHandle, Get-throws)
///   B – HealFlatHandler in isolation
///   C – HealPercentHandler in isolation
///   D – ApplyStatusHandler in isolation
///   E – DamageFlatHandler in isolation
///   F – Custom handler substitution — proves zero BattleEngine changes needed
/// </summary>
public sealed class EffectHandlerTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly IEffectHandlerRegistry DefaultRegistry =
        PocklingGameLogic.Default.Get<IEffectHandlerRegistry>();
    private static readonly IConditionEvaluatorRegistry CEV =
        PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>();
    private static readonly ITargetSelectorRegistry TSR =
        PocklingGameLogic.Default.Get<ITargetSelectorRegistry>();

    // ── helpers ──────────────────────────────────────────────────────────────

    private static CreatureInstance MakeCreature(string speciesId, int currentHp, int maxHp)
    {
        var c = StarterFactory.CreateCreature(speciesId, SC, GC);
        return c with { CurrentHp = currentHp, MaxHp = maxHp };
    }

    private static EffectContext MakeCtx(
        CreatureInstance actor,
        List<CreatureInstance> working,
        int targetIndex = 0)
        => new()
        {
            Actor           = actor,
            Allies          = new List<CreatureInstance> { actor },
            ActorIndex      = 0,
            Working         = working,
            TargetIndex     = targetIndex,
            Rng             = new DeterministicRng(1, 0),
            Log             = [],
            Why             = new ActionExplanation("test", "Test", "desc", GambitEvent.OnAttack),
            TargetSelectors = TSR,
            GambitId        = "test_gambit",
            GambitName      = "Test Gambit",
        };

    // ── A: Registry integrity ─────────────────────────────────────────────────

    [Fact]
    public void BuiltInHandlers_CoversAllEffectTypes()
    {
        var registry = BuiltInEffectHandlers.CreateRegistry();
        foreach (var type in new[]
        {
            GambitEffectType.HealFlat,
            GambitEffectType.HealPercent,
            GambitEffectType.ApplyStatus,
            GambitEffectType.DamageFlat,
        })
        {
            Assert.True(registry.CanHandle(type), $"Missing handler for {type}");
        }
    }

    [Theory]
    [InlineData(GambitEffectType.HealFlat)]
    [InlineData(GambitEffectType.HealPercent)]
    [InlineData(GambitEffectType.ApplyStatus)]
    [InlineData(GambitEffectType.DamageFlat)]
    public void CanHandle_BuiltInType_ReturnsTrue(GambitEffectType type)
        => Assert.True(DefaultRegistry.CanHandle(type));

    [Fact]
    public void CanHandle_UnregisteredType_ReturnsFalse()
    {
        // A registry with only HealFlat cannot handle DamageFlat.
        var partial = new EffectHandlerRegistry(new IEffectHandler[] { new HealFlatHandler() });
        Assert.False(partial.CanHandle(GambitEffectType.DamageFlat));
    }

    [Fact]
    public void Get_UnknownType_ThrowsKeyNotFoundException()
    {
        var partial = new EffectHandlerRegistry(new IEffectHandler[] { new HealFlatHandler() });
        Assert.Throws<KeyNotFoundException>(() => partial.Get(GambitEffectType.DamageFlat));
    }

    // ── B: HealFlatHandler ────────────────────────────────────────────────────

    [Fact]
    public void HealFlat_Self_HealsActorAndLogsHeal()
    {
        var actor  = MakeCreature("embrix", currentHp: 50, maxHp: 100);
        var ctx    = MakeCtx(actor, []);
        var effect = new GambitEffect(GambitEffectType.HealFlat, GambitEffectTarget.Self, 20);

        new HealFlatHandler().Execute(effect, ctx);

        Assert.Equal(70, ctx.Actor.CurrentHp);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleHitFlags.Heal, ctx.Log[0].HitFlags);
    }

    [Fact]
    public void HealFlat_ActorAtMaxHp_NoEffect()
    {
        var actor  = MakeCreature("embrix", currentHp: 100, maxHp: 100);
        var ctx    = MakeCtx(actor, []);
        var effect = new GambitEffect(GambitEffectType.HealFlat, GambitEffectTarget.Self, 20);

        new HealFlatHandler().Execute(effect, ctx);

        Assert.Equal(100, ctx.Actor.CurrentHp);
        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void HealFlat_WrongTarget_NoEffect()
    {
        var actor   = MakeCreature("embrix", currentHp: 40, maxHp: 100);
        var ctx     = MakeCtx(actor, []);
        var effect  = new GambitEffect(GambitEffectType.HealFlat, GambitEffectTarget.Target, 20);

        new HealFlatHandler().Execute(effect, ctx);

        Assert.Equal(40, ctx.Actor.CurrentHp);
        Assert.Empty(ctx.Log);
    }

    // ── C: HealPercentHandler ─────────────────────────────────────────────────

    [Fact]
    public void HealPercent_25Pct_RestoresCorrectAmount()
    {
        var actor  = MakeCreature("embrix", currentHp: 40, maxHp: 100);
        var ctx    = MakeCtx(actor, []);
        var effect = new GambitEffect(GambitEffectType.HealPercent, GambitEffectTarget.Self, 25);

        new HealPercentHandler().Execute(effect, ctx);

        // 25% of 100 = 25; 40 + 25 = 65
        Assert.Equal(65, ctx.Actor.CurrentHp);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleHitFlags.Heal, ctx.Log[0].HitFlags);
    }

    [Fact]
    public void HealPercent_ActorAtMaxHp_NoEffect()
    {
        var actor  = MakeCreature("embrix", currentHp: 100, maxHp: 100);
        var ctx    = MakeCtx(actor, []);
        var effect = new GambitEffect(GambitEffectType.HealPercent, GambitEffectTarget.Self, 50);

        new HealPercentHandler().Execute(effect, ctx);

        Assert.Equal(100, ctx.Actor.CurrentHp);
        Assert.Empty(ctx.Log);
    }

    // ── D: ApplyStatusHandler ─────────────────────────────────────────────────

    [Fact]
    public void ApplyStatus_Target_AppliesStatus()
    {
        var actor   = MakeCreature("embrix",  currentHp: 100, maxHp: 100);
        var target  = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var working = new List<CreatureInstance> { target };
        var ctx     = MakeCtx(actor, working, targetIndex: 0);
        var effect  = new GambitEffect(
            GambitEffectType.ApplyStatus, GambitEffectTarget.Target,
            Status: StatusEffect.Burn);

        new ApplyStatusHandler().Execute(effect, ctx);

        Assert.Equal(StatusEffect.Burn, ctx.Working[0].Status);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.StatusApplied, ctx.Log[0].EventType);
    }

    [Fact]
    public void ApplyStatus_Target_SkipsAlreadyStatused()
    {
        var actor   = MakeCreature("embrix",  currentHp: 100, maxHp: 100);
        var target  = MakeCreature("frostmaw", currentHp: 100, maxHp: 100) with { Status = StatusEffect.Burn };
        var working = new List<CreatureInstance> { target };
        var ctx     = MakeCtx(actor, working, targetIndex: 0);
        var effect  = new GambitEffect(
            GambitEffectType.ApplyStatus, GambitEffectTarget.Target,
            Status: StatusEffect.Freeze);

        new ApplyStatusHandler().Execute(effect, ctx);

        Assert.Equal(StatusEffect.Burn, ctx.Working[0].Status); // unchanged
        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void ApplyStatus_AllOpponents_StatusesAllLiveTargets()
    {
        var actor   = MakeCreature("embrix",   currentHp: 100, maxHp: 100);
        var t1      = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var t2      = MakeCreature("grubmite", currentHp: 100, maxHp: 100);
        var working = new List<CreatureInstance> { t1, t2 };
        var ctx     = MakeCtx(actor, working);
        var effect  = new GambitEffect(
            GambitEffectType.ApplyStatus, GambitEffectTarget.AllOpponents,
            Status: StatusEffect.Poison);

        new ApplyStatusHandler().Execute(effect, ctx);

        Assert.Equal(StatusEffect.Poison, ctx.Working[0].Status);
        Assert.Equal(StatusEffect.Poison, ctx.Working[1].Status);
        Assert.Equal(2, ctx.Log.Count);
    }

    // ── E: DamageFlatHandler ──────────────────────────────────────────────────

    [Fact]
    public void DamageFlat_Target_ReducesHpAndSetsDealtDamage()
    {
        var actor   = MakeCreature("embrix",   currentHp: 100, maxHp: 100);
        var target  = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var working = new List<CreatureInstance> { target };
        var ctx     = MakeCtx(actor, working, targetIndex: 0);
        var effect  = new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 10);

        new DamageFlatHandler().Execute(effect, ctx);

        Assert.True(ctx.Working[0].CurrentHp < 100);
        Assert.True(ctx.DealtDamage);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.Attack, ctx.Log[0].EventType);
    }

    [Fact]
    public void DamageFlat_AllOpponents_DamagesBothEnemies()
    {
        var actor   = MakeCreature("embrix",   currentHp: 100, maxHp: 100);
        var t1      = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var t2      = MakeCreature("grubmite", currentHp: 100, maxHp: 100);
        var working = new List<CreatureInstance> { t1, t2 };
        var ctx     = MakeCtx(actor, working);
        var effect  = new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.AllOpponents, 10);

        new DamageFlatHandler().Execute(effect, ctx);

        Assert.True(ctx.Working[0].CurrentHp < 100);
        Assert.True(ctx.Working[1].CurrentHp < 100);
        Assert.True(ctx.DealtDamage);
        Assert.Equal(2, ctx.Log.Count);
    }

    // ── G: Custom handler substitution (open/closed proof) ───────────────────

    /// <summary>
    /// A recording handler that replaces DamageFlat but intentionally
    /// does nothing — proving the registry can be swapped without touching BattleEngine.
    /// </summary>
    private sealed class RecordingNoOpHandler : IEffectHandler
    {
        public GambitEffectType EffectType => GambitEffectType.DamageFlat;
        public int ExecuteCount { get; private set; }

        public void Execute(GambitEffect effect, EffectContext ctx) => ExecuteCount++;
    }

    [Fact]
    public void CustomHandler_Registered_IsDispatchedByBattleEngine()
    {
        var recorder = new RecordingNoOpHandler();
        // Build a registry with the custom handler overriding DamageFlat.
        var handlers = BuiltInEffectHandlers.All
            .Where(h => h.EffectType != GambitEffectType.DamageFlat)
            .Append(recorder);
        var registry = new EffectHandlerRegistry(handlers);

        var embrix    = StarterFactory.CreateCreature("embrix", SC, GC);
        var frostmaw  = StarterFactory.CreateCreature("frostmaw", SC, GC);
        var playerParty = Party.FromMembers(new[] { embrix });
        var enemyParty  = Party.FromMembers(new[] { frostmaw });

        BattleEngine.ExecuteRound(
            playerParty, enemyParty, rngSeed: 42, rngCounter: 0,
            GC, registry,
            PocklingGameLogic.Default.Get<ITurnPhaseRegistry>(),
            CEV, TSR);

        Assert.True(recorder.ExecuteCount > 0,
            "Custom DamageFlat recording handler should have been invoked by BattleEngine.");
    }
}
