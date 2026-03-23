using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Xunit;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the ConditionGroup compositing system (scalability wall #2).
///
/// Coverage:
///   A – JSON round-trip: composite gambits deserialize correctly
///   B – All (AND) combinator: passes only when every clause passes
///   C – Any (OR) combinator: passes when at least one clause passes
///   D – None (NOR) combinator: passes when no clause passes
///   E – Empty-clause edge cases (identity values)
///   F – Legacy single-clause Condition still works unchanged
///   G – ConditionGroup takes priority over legacy Condition when both present
/// </summary>
public sealed class ConditionCompositeTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly IEffectHandlerRegistry EH =
        PocklingGameLogic.Default.Get<IEffectHandlerRegistry>();
    private static readonly IConditionEvaluatorRegistry CEV =
        PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>();
    private static readonly ITargetSelectorRegistry TSR =
        PocklingGameLogic.Default.Get<ITargetSelectorRegistry>();

    // ── helpers ──────────────────────────────────────────────────────────────

    private static CreatureInstance MakeCreature(string speciesId, int currentHp, int maxHp,
        StatusEffect status = StatusEffect.None, string[]? gambits = null)
    {
        var c = StarterFactory.CreateCreature(speciesId, SC, GC);
        c = c with { CurrentHp = currentHp, MaxHp = maxHp, Status = status };
        if (gambits is not null)
        {
            var slots = gambits.Select(id =>
            {
                var def = GC.Get(id);
                var phase = def.Id != "none" ? def.Event : GambitEvent.OnAttack;
                return new RuleSlot(RuleCondition.Always, id) { Phase = phase, Force = false };
            }).ToArray();
            c = c with { RuleSheet = new RuleSheet("_dt", "Dynamic", slots) };
        }
        return c;
    }

    /// <summary>
    /// Builds a self-contained <see cref="PocklingGameConfigs"/> that merges the
    /// default catalog gambits with the provided extra definitions.
    /// </summary>
    private static PocklingGameConfigs ConfigsWithExtras(params GambitDefinition[] extras)
    {
        var all = GC.GetAll().Concat(extras).ToList();
        var catalog = new GambitCatalog(all);
        return new PocklingGameConfigs(
            SC,
            PocklingGameConfigs.Default.Get<IShopCatalog>(),
            catalog,
            PocklingGameConfigs.Default.Get<IRuleSheetCatalog>(),
            PocklingGameConfigs.Default.Get<IFloorPresetCatalog>(),
            PocklingGameConfigs.Default.Get<ILoreChunkConfigs>(),
            PocklingGameConfigs.Default.Get<IMonsterLoreConfigs>());
    }

    /// <summary>Runs one round and returns the attack-type log entries.</summary>
    private static IReadOnlyList<BattleLogEntry> RunRound(
        CreatureInstance attacker,
        CreatureInstance defender,
        PocklingGameConfigs? configs = null)
    {
        configs ??= PocklingGameConfigs.Default;
        var player = Party.FromMembers(new[] { attacker });
        var enemy  = Party.FromMembers(new[] { defender });
        var result = BattleEngine.ExecuteRound(
            player, enemy, rngSeed: 42, rngCounter: 0,
            configs.Get<IGambitCatalog>(),
            EH,
            PocklingGameLogic.Default.Get<ITurnPhaseRegistry>(),
            CEV, TSR);
        return result.Log;
    }

    // ── A: JSON round-trip ────────────────────────────────────────────────────

    [Fact]
    public void Catalog_DoubleDown_HasAllCompositeCondition()
    {
        var g = GC.Get("double_down");
        Assert.NotNull(g.ConditionGroup);
        Assert.Equal(ConditionCombinator.All, g.ConditionGroup!.Combinator);
        Assert.Equal(2, g.ConditionGroup.Clauses.Count);
        Assert.Equal(GambitConditionType.SelfHpBelowPercent, g.ConditionGroup.Clauses[0].Type);
        Assert.Equal(50, g.ConditionGroup.Clauses[0].Percent);
        Assert.Equal(GambitConditionType.TargetHasStatus,    g.ConditionGroup.Clauses[1].Type);
        Assert.Equal(StatusEffect.Burn,                      g.ConditionGroup.Clauses[1].StatusFilter);
    }

    [Fact]
    public void Catalog_WoundedFury_HasAnyCompositeCondition()
    {
        var g = GC.Get("wounded_fury");
        Assert.NotNull(g.ConditionGroup);
        Assert.Equal(ConditionCombinator.Any, g.ConditionGroup!.Combinator);
        Assert.Equal(2, g.ConditionGroup.Clauses.Count);
        Assert.Equal(GambitConditionType.SelfHpBelowPercent, g.ConditionGroup.Clauses[0].Type);
        Assert.Equal(25, g.ConditionGroup.Clauses[0].Percent);
        Assert.Equal(GambitConditionType.TargetHasStatus,    g.ConditionGroup.Clauses[1].Type);
        Assert.Equal(StatusEffect.Corroded,                  g.ConditionGroup.Clauses[1].StatusFilter);
    }

    [Fact]
    public void Catalog_ExistingGambit_HasNullConditionGroup()
    {
        // Existing gambits should not be affected by the new field.
        var g = GC.Get("burn_chase");
        Assert.Null(g.ConditionGroup);
        Assert.Equal(GambitConditionType.TargetHasStatus, g.Condition.Type);
    }

    // ── B: All (AND) combinator ───────────────────────────────────────────────

    [Fact]
    public void All_BothClausesPass_GambitFires()
    {
        // double_down: HP < 50% AND target burning → must fire
        var attacker = MakeCreature("embrix",  currentHp: 30, maxHp: 100,
            gambits: ["double_down"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Burn);

        var log = RunRound(attacker, defender);

        Assert.Contains(log, e => e.EventType == BattleEventType.Attack && e.MoveId == "double_down");
    }

    [Fact]
    public void All_FirstClauseFails_GambitDoesNotFire()
    {
        // double_down: HP = 100 % (above 50 %) AND target burning → must NOT fire
        var attacker = MakeCreature("embrix",  currentHp: 100, maxHp: 100,
            gambits: ["double_down"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Burn);

        var log = RunRound(attacker, defender);

        Assert.DoesNotContain(log, e => e.MoveId == "double_down");
    }

    [Fact]
    public void All_SecondClauseFails_GambitDoesNotFire()
    {
        // double_down: HP < 50% AND target clean (not burning) → must NOT fire
        var attacker = MakeCreature("embrix",  currentHp: 30, maxHp: 100,
            gambits: ["double_down"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);

        var log = RunRound(attacker, defender);

        Assert.DoesNotContain(log, e => e.MoveId == "double_down");
    }

    [Fact]
    public void All_BothClausesFail_GambitDoesNotFire()
    {
        var attacker = MakeCreature("embrix",  currentHp: 80, maxHp: 100,
            gambits: ["double_down"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);

        var log = RunRound(attacker, defender);

        Assert.DoesNotContain(log, e => e.MoveId == "double_down");
    }

    // ── C: Any (OR) combinator ────────────────────────────────────────────────

    [Fact]
    public void Any_OnlyFirstClausePasses_GambitFires()
    {
        // wounded_fury: HP < 25% (25% of 100 = 25 — below 25 means < 25, so 24 or less)
        var attacker = MakeCreature("embrix",  currentHp: 24, maxHp: 100,
            gambits: ["wounded_fury"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100); // clean

        var log = RunRound(attacker, defender);

        Assert.Contains(log, e => e.EventType == BattleEventType.Attack && e.MoveId == "wounded_fury");
    }

    [Fact]
    public void Any_OnlySecondClausePasses_GambitFires()
    {
        // wounded_fury: HP = 50% (above 25%) but target is corroded
        var attacker = MakeCreature("embrix",  currentHp: 50, maxHp: 100,
            gambits: ["wounded_fury"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Corroded);

        var log = RunRound(attacker, defender);

        Assert.Contains(log, e => e.EventType == BattleEventType.Attack && e.MoveId == "wounded_fury");
    }

    [Fact]
    public void Any_BothClausesPass_GambitFires()
    {
        // wounded_fury: HP < 25% AND target corroded — still fires (any one is enough)
        var attacker = MakeCreature("embrix",  currentHp: 10, maxHp: 100,
            gambits: ["wounded_fury"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Corroded);

        var log = RunRound(attacker, defender);

        Assert.Contains(log, e => e.EventType == BattleEventType.Attack && e.MoveId == "wounded_fury");
    }

    [Fact]
    public void Any_NeitherClausePasses_GambitDoesNotFire()
    {
        // wounded_fury: HP = 50% (above 25%) and target is clean
        var attacker = MakeCreature("embrix",  currentHp: 50, maxHp: 100,
            gambits: ["wounded_fury"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);

        var log = RunRound(attacker, defender);

        Assert.DoesNotContain(log, e => e.MoveId == "wounded_fury");
    }

    // ── D: None (NOR) combinator ──────────────────────────────────────────────

    [Fact]
    public void None_NoClausePasses_GambitFires()
    {
        // None: fires when NEITHER SelfHpBelowPercent(50) NOR TargetHasBurn
        // → attacker is healthy, target is clean → should fire
        var noneGambit = new GambitDefinition(
            "test_none", "Test None", "desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always), // legacy field is irrelevant
            new[]
            {
                new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 1)
            })
        {
            ConditionGroup = new ConditionGroup(ConditionCombinator.None, new[]
            {
                new GambitCondition(GambitConditionType.SelfHpBelowPercent, Percent: 50),
                new GambitCondition(GambitConditionType.TargetHasStatus, StatusFilter: StatusEffect.Burn),
            }),
            Exclusive = true,
        };
        var configs = ConfigsWithExtras(noneGambit);

        var attacker = MakeCreature("embrix",  currentHp: 80, maxHp: 100, // HP >= 50 %
            gambits: ["test_none"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100); // clean

        var log = RunRound(attacker, defender, configs);

        Assert.Contains(log, e => e.EventType == BattleEventType.Attack && e.MoveId == "test_none");
    }

    [Fact]
    public void None_AnyClausePasses_GambitDoesNotFire()
    {
        // None: does NOT fire when the target IS burning (second clause passes)
        var noneGambit = new GambitDefinition(
            "test_none", "Test None", "desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),
            new[]
            {
                new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 1)
            })
        {
            ConditionGroup = new ConditionGroup(ConditionCombinator.None, new[]
            {
                new GambitCondition(GambitConditionType.SelfHpBelowPercent, Percent: 50),
                new GambitCondition(GambitConditionType.TargetHasStatus, StatusFilter: StatusEffect.Burn),
            }),
            Exclusive = true,
        };
        var configs = ConfigsWithExtras(noneGambit);

        var attacker = MakeCreature("embrix",  currentHp: 80, maxHp: 100,
            gambits: ["test_none"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Burn); // <– second clause passes

        var log = RunRound(attacker, defender, configs);

        Assert.DoesNotContain(log, e => e.MoveId == "test_none");
    }

    // ── E: Empty-clause edge cases (identity values) ─────────────────────────

    [Theory]
    [InlineData(ConditionCombinator.All,  true)]   // empty All  → true  (identity of AND)
    [InlineData(ConditionCombinator.None, true)]   // empty None → true  (nothing to violate)
    public void EmptyClauses_AllAndNone_EvaluateToTrue(ConditionCombinator combinator, bool shouldFire)
    {
        var testGambit = new GambitDefinition(
            "test_empty", "Test Empty", "desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),
            new[] { new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 1) })
        {
            ConditionGroup = new ConditionGroup(combinator, Array.Empty<GambitCondition>()),
            Exclusive = true,
        };
        var configs = ConfigsWithExtras(testGambit);

        var attacker = MakeCreature("embrix",  currentHp: 100, maxHp: 100, gambits: ["test_empty"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var log      = RunRound(attacker, defender, configs);

        if (shouldFire)
            Assert.Contains(log, e => e.MoveId == "test_empty");
        else
            Assert.DoesNotContain(log, e => e.MoveId == "test_empty");
    }

    [Fact]
    public void EmptyClauses_Any_EvaluatesToFalse()
    {
        // Empty Any → false (identity of OR) — gambit must NOT fire
        var testGambit = new GambitDefinition(
            "test_empty_any", "Test Empty Any", "desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),
            new[] { new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 1) })
        {
            ConditionGroup = new ConditionGroup(ConditionCombinator.Any, Array.Empty<GambitCondition>()),
            Exclusive = true,
        };
        var configs = ConfigsWithExtras(testGambit);

        var attacker = MakeCreature("embrix",  currentHp: 100, maxHp: 100, gambits: ["test_empty_any"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var log      = RunRound(attacker, defender, configs);

        Assert.DoesNotContain(log, e => e.MoveId == "test_empty_any");
    }

    // ── F: Legacy single-clause Condition still works ─────────────────────────

    [Fact]
    public void Legacy_TargetHasStatus_StillWorksWith_NullConditionGroup()
    {
        // burn_chase has no ConditionGroup → falls through to legacy Condition
        var attacker = MakeCreature("embrix",  currentHp: 100, maxHp: 100,
            gambits: ["burn_chase", "embrix_blaze_claw"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100,
            status: StatusEffect.Burn);

        var log = RunRound(attacker, defender);

        Assert.Contains(log, e => e.MoveId == "burn_chase");
        Assert.DoesNotContain(log, e => e.MoveId == "embrix_blaze_claw"); // exclusive gate prevents fallback
    }

    // ── G: ConditionGroup takes priority over legacy Condition ────────────────

    [Fact]
    public void ConditionGroup_TakesPriorityOver_LegacyCondition()
    {
        // Create a gambit where legacy Condition = Always BUT ConditionGroup = Any([SelfHpBelowPercent(10)])
        // → the group should win. With HP at 80% the gambit must NOT fire.
        var contradictory = new GambitDefinition(
            "test_priority", "Test Priority", "desc",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),  // legacy says fire always
            new[] { new GambitEffect(GambitEffectType.DamageFlat, GambitEffectTarget.Target, 1) })
        {
            ConditionGroup = new ConditionGroup(ConditionCombinator.Any, new[]
            {
                new GambitCondition(GambitConditionType.SelfHpBelowPercent, Percent: 10),
            }),
            Exclusive = true,
        };
        var configs = ConfigsWithExtras(contradictory);

        var attacker = MakeCreature("embrix",  currentHp: 80, maxHp: 100, // HP > 10 %
            gambits: ["test_priority"]);
        var defender = MakeCreature("frostmaw", currentHp: 100, maxHp: 100);
        var log      = RunRound(attacker, defender, configs);

        // ConditionGroup should win → HP not below 10 % → gambit must NOT fire
        Assert.DoesNotContain(log, e => e.MoveId == "test_priority");

        // Confirm it DOES fire at low HP (group condition satisfied)
        var lowHp    = attacker with { CurrentHp = 5 };
        var log2     = RunRound(lowHp, defender, configs);
        Assert.Contains(log2, e => e.EventType == BattleEventType.Attack && e.MoveId == "test_priority");
    }
}
