using System.Reflection;
using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Effects;
using Pocklings.GameLogic.Battle.Evaluators;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

public sealed class BattleCoverageGapTests
{
    private static readonly ISpeciesCatalog SpeciesCatalog = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog GambitCatalog = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly ITargetSelectorRegistry TargetSelectors =
        PocklingGameLogic.Default.Get<ITargetSelectorRegistry>();
    private static readonly IConditionEvaluatorRegistry ConditionEvaluators =
        PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>();

    [Fact]
    public void PullHandler_NoCombatPositions_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0);

        new PullHandler().Execute(
            new GambitEffect(GambitEffectType.Pull, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Empty(ctx.Log);
        Assert.Equal("target", ctx.Working[0].InstanceId);
    }

    [Fact]
    public void PullHandler_InvalidTargetIndex_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
            [target.InstanceId] = new GridPos(4, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 2, positions);

        new PullHandler().Execute(
            new GambitEffect(GambitEffectType.Pull, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Equal(new GridPos(4, 1), positions[target.InstanceId]);
        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void PullHandler_MissingActorPosition_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [target.InstanceId] = new GridPos(4, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new PullHandler().Execute(
            new GambitEffect(GambitEffectType.Pull, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Equal(new GridPos(4, 1), positions[target.InstanceId]);
        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void PullHandler_MissingTargetPosition_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new PullHandler().Execute(
            new GambitEffect(GambitEffectType.Pull, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void PullHandler_MovesTargetTowardActor_AndLogsMove()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(2, 2),
            [target.InstanceId] = new GridPos(5, 2),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new PullHandler().Execute(
            new GambitEffect(GambitEffectType.Pull, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Equal(new GridPos(4, 2), positions[target.InstanceId]);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.Move, ctx.Log[0].EventType);
        Assert.Equal(target.InstanceId, ctx.Log[0].ActorId);
        Assert.Equal(new GridPos(4, 2), ctx.Log[0].MoveTo);
    }

    [Fact]
    public void KnockbackHandler_MovesTargetAway_AndLogsMoveDestination()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(2, 2),
            [target.InstanceId] = new GridPos(3, 2),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new KnockbackHandler().Execute(
            new GambitEffect(GambitEffectType.Knockback, GambitEffectTarget.Target, Value: 1),
            ctx);

        Assert.Equal(new GridPos(4, 2), positions[target.InstanceId]);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.Move, ctx.Log[0].EventType);
        Assert.Equal(target.InstanceId, ctx.Log[0].ActorId);
        Assert.Equal(new GridPos(4, 2), ctx.Log[0].MoveTo);
    }

    [Fact]
    public void MaintainDistanceHandler_NoCombatPositions_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 3),
            ctx);

        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void MaintainDistanceHandler_InvalidTargetIndex_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
            [target.InstanceId] = new GridPos(2, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 3, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 3),
            ctx);

        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void MaintainDistanceHandler_MissingActorPosition_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [target.InstanceId] = new GridPos(2, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 3),
            ctx);

        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void MaintainDistanceHandler_MissingTargetPosition_NoOp()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 3),
            ctx);

        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void MaintainDistanceHandler_AtDesiredDistance_NoMove()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
            [target.InstanceId] = new GridPos(3, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 2),
            ctx);

        Assert.Equal(new GridPos(1, 1), positions[actor.InstanceId]);
        Assert.Empty(ctx.Log);
    }

    [Fact]
    public void MaintainDistanceHandler_TooClose_StepsAway()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(5, 5),
            [target.InstanceId] = new GridPos(6, 5),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 3),
            ctx);

        Assert.Equal(new GridPos(4, 5), positions[actor.InstanceId]);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.Move, ctx.Log[0].EventType);
        Assert.Equal(new GridPos(4, 5), ctx.Log[0].MoveTo);
    }

    [Fact]
    public void MaintainDistanceHandler_TooFar_StepsToward()
    {
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var positions = new Dictionary<string, GridPos>
        {
            [actor.InstanceId] = new GridPos(1, 1),
            [target.InstanceId] = new GridPos(5, 1),
        };
        var ctx = MakeEffectContext(actor, new List<CreatureInstance> { target }, targetIndex: 0, positions);

        new MaintainDistanceHandler().Execute(
            new GambitEffect(GambitEffectType.MaintainDistance, GambitEffectTarget.Target, Value: 2),
            ctx);

        Assert.Equal(new GridPos(2, 1), positions[actor.InstanceId]);
        Assert.Single(ctx.Log);
        Assert.Equal(BattleEventType.Move, ctx.Log[0].EventType);
        Assert.Equal(new GridPos(2, 1), ctx.Log[0].MoveTo);
    }

    [Fact]
    public void EnemyAtDistanceEvaluator_CoversMissingPositionsAndExactDistance()
    {
        var evaluator = new EnemyAtDistanceEvaluator();
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var condition = new GambitCondition(GambitConditionType.EnemyAtDistance, Percent: 3);

        var missingActor = evaluator.Evaluate(condition, actor, target,
            new Dictionary<string, GridPos> { [target.InstanceId] = new GridPos(3, 1) });
        var missingTarget = evaluator.Evaluate(condition, actor, target,
            new Dictionary<string, GridPos> { [actor.InstanceId] = new GridPos(0, 1) });
        var exact = evaluator.Evaluate(condition, actor, target,
            new Dictionary<string, GridPos>
            {
                [actor.InstanceId] = new GridPos(0, 0),
                [target.InstanceId] = new GridPos(1, 2),
            });

        Assert.False(missingActor);
        Assert.False(missingTarget);
        Assert.True(exact);
    }

    [Fact]
    public void PositionalHelper_StepToward_UsesYWhenDyDominant()
    {
        var method = GetNonPublicTypeMethod(
            "Pocklings.GameLogic.Battle.Effects.PositionalEffectHelper",
            "StepToward");

        var next = (GridPos)method.Invoke(null, new object[] { new GridPos(0, 0), new GridPos(1, 3) })!;
        Assert.Equal(new GridPos(0, 1), next);
    }

    [Fact]
    public void PositionalHelper_StepAway_UsesYWhenDyDominant()
    {
        var method = GetNonPublicTypeMethod(
            "Pocklings.GameLogic.Battle.Effects.PositionalEffectHelper",
            "StepAway");

        var next = (GridPos)method.Invoke(null, new object[] { new GridPos(5, 5), new GridPos(4, 1) })!;
        Assert.Equal(new GridPos(5, 6), next);
    }

    [Fact]
    public void GambitLogic_EvaluateRuleSheet_ReturnsResolvedGambit()
    {
        var method = GetPrivateStaticMethod(typeof(GambitLogic), "EvaluateRuleSheet");
        var actor = Make("embrix", "actor");
        actor = actor with
        {
            RuleSheet = new RuleSheet("rs", "Rule Sheet", new[]
            {
                new RuleSlot(new RuleCondition(RuleConditionType.SelfHpBelowPercent, Percent: 1), "embrix_blaze_claw"),
                new RuleSlot(RuleCondition.Always, "embrix_blaze_claw"),
            }),
        };
        var opponents = new List<CreatureInstance> { Make("tidepaw", "target") };

        var resolved = (string?)method.Invoke(null, new object[] { actor, opponents, 0, GambitCatalog });
        Assert.Equal("embrix_blaze_claw", resolved);
    }

    [Fact]
    public void GambitLogic_EvaluateRuleSheet_ReturnsNullWhenNoResolution()
    {
        var method = GetPrivateStaticMethod(typeof(GambitLogic), "EvaluateRuleSheet");
        var customCatalog = new GambitCatalog(new[]
        {
            new GambitDefinition(
                "none",
                "None",
                "Fallback",
                GambitEvent.OnAttack,
                new GambitCondition(GambitConditionType.Always),
                Array.Empty<GambitEffect>()),
            new GambitDefinition(
                "heal_only",
                "Heal Only",
                "No damage effects",
                GambitEvent.OnAttack,
                new GambitCondition(GambitConditionType.Always),
                new[] { new GambitEffect(GambitEffectType.HealFlat, GambitEffectTarget.Self, Value: 5) }),
        });

        var actor = Make("embrix", "actor");
        actor = actor with
        {
            RuleSheet = new RuleSheet("rs", "Rule Sheet", new[]
            {
                new RuleSlot(RuleCondition.Always, "_damage_any"),
                new RuleSlot(RuleCondition.Always, "heal_only", Enabled: false) { Force = false },
            }),
        };
        var opponents = new List<CreatureInstance> { Make("tidepaw", "target") };

        var resolved = (string?)method.Invoke(null, new object[] { actor, opponents, 0, customCatalog });
        Assert.Null(resolved);
    }

    [Fact]
    public void GambitLogic_EvaluateRuleSheet_DamageAny_ResolvesFirstDamageGambit()
    {
        var method = GetPrivateStaticMethod(typeof(GambitLogic), "EvaluateRuleSheet");
        var actor = Make("embrix", "actor");
        actor = actor with
        {
            RuleSheet = new RuleSheet("rs", "Rule Sheet", new[]
            {
                new RuleSlot(RuleCondition.Always, "_damage_any"),
                new RuleSlot(RuleCondition.Always, "embrix_blaze_claw") { Force = false },
            }),
        };
        var opponents = new List<CreatureInstance> { Make("tidepaw", "target") };

        var resolved = (string?)method.Invoke(null, new object[] { actor, opponents, 0, GambitCatalog });
        Assert.Equal("embrix_blaze_claw", resolved);
    }

    [Fact]
    public void GambitLogic_EvalRuleCondition_CoversTargetStatusOutnumberedAndUnknown()
    {
        var method = GetPrivateStaticMethod(typeof(GambitLogic), "EvalRuleCondition");
        var actor = Make("embrix", "actor");
        var opponents = new List<CreatureInstance>
        {
            Make("tidepaw", "target") with { Status = StatusEffect.Burn },
            Make("grubmite", "extra"),
        };

        var hasAnyStatus = (bool)method.Invoke(null, new object[]
        {
            new RuleCondition(RuleConditionType.TargetHasStatus),
            actor,
            opponents,
            0,
        })!;
        var hasSpecificStatus = (bool)method.Invoke(null, new object[]
        {
            new RuleCondition(RuleConditionType.TargetHasStatus, StatusFilter: StatusEffect.Burn),
            actor,
            opponents,
            0,
        })!;
        var wrongSpecificStatus = (bool)method.Invoke(null, new object[]
        {
            new RuleCondition(RuleConditionType.TargetHasStatus, StatusFilter: StatusEffect.Freeze),
            actor,
            opponents,
            0,
        })!;
        var outnumbered = (bool)method.Invoke(null, new object[]
        {
            new RuleCondition(RuleConditionType.IsOutnumbered),
            actor,
            opponents,
            0,
        })!;
        var unknown = (bool)method.Invoke(null, new object[]
        {
            new RuleCondition((RuleConditionType)999),
            actor,
            opponents,
            0,
        })!;

        Assert.True(hasAnyStatus);
        Assert.True(hasSpecificStatus);
        Assert.False(wrongSpecificStatus);
        Assert.True(outnumbered);
        Assert.False(unknown);
    }

    [Fact]
    public void GambitLogic_ConditionMet_InvalidCombinator_ReturnsFalse()
    {
        var method = GetPrivateStaticMethod(typeof(GambitLogic), "ConditionMet");
        var actor = Make("embrix", "actor");
        var target = Make("tidepaw", "target");
        var gambit = new GambitDefinition(
            "invalid_combinator",
            "Invalid Combinator",
            "Invalid combinator test",
            GambitEvent.OnAttack,
            new GambitCondition(GambitConditionType.Always),
            Array.Empty<GambitEffect>())
        {
            ConditionGroup = new ConditionGroup(
                (ConditionCombinator)999,
                new[] { new GambitCondition(GambitConditionType.Always) }),
        };

        var passes = (bool)method.Invoke(null, new object?[]
        {
            gambit,
            actor,
            target,
            ConditionEvaluators,
            null,
        })!;

        Assert.False(passes);
    }

    [Fact]
    public void ExecuteRound_SleepWithOneTurnLeft_ClearsStatusAfterBlockedTurn()
    {
        var player = Party.FromMembers(new[]
        {
            Make("embrix", "p1") with { Status = StatusEffect.Sleep, StatusTurnsLeft = 1 },
        });
        var enemy = Party.FromMembers(new[] { Make("tidepaw", "e1") });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 0);
        var updated = result.UpdatedPlayerParty.Members[0];

        Assert.Equal(StatusEffect.None, updated.Status);
        Assert.Equal(0, updated.StatusTurnsLeft);
        Assert.Contains(result.Log, e => e.EventType == BattleEventType.CantMove && e.ActorId == "p1");
    }

    [Fact]
    public void ExecuteRound_FreezeWithTwoTurnsLeft_DecrementsCounterAndKeepsStatus()
    {
        var player = Party.FromMembers(new[]
        {
            Make("embrix", "p1") with { Status = StatusEffect.Freeze, StatusTurnsLeft = 2 },
        });
        var enemy = Party.FromMembers(new[] { Make("tidepaw", "e1") });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 0);
        var updated = result.UpdatedPlayerParty.Members[0];

        Assert.Equal(StatusEffect.Freeze, updated.Status);
        Assert.Equal(1, updated.StatusTurnsLeft);
        Assert.Contains(result.Log, e => e.EventType == BattleEventType.CantMove && e.ActorId == "p1");
    }

    [Fact]
    public void ExecuteRound_AttackEntries_IncludeActorTargetAndDamageInDescription()
    {
        var player = Party.FromMembers(new[] { Make("embrix", "p1") });
        var enemy = Party.FromMembers(new[] { Make("tidepaw", "e1") });
        var namesById = player.Members
            .Concat(enemy.Members)
            .ToDictionary(c => c.InstanceId, c => c.Nickname);

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 7, rngCounter: 0);
        var attacks = result.Log.Where(e => e.EventType == BattleEventType.Attack).ToList();

        Assert.NotEmpty(attacks);
        foreach (var attack in attacks)
        {
            Assert.True(namesById.TryGetValue(attack.ActorId, out var actorName));
            Assert.Contains(actorName!, attack.Description);

            Assert.NotNull(attack.TargetId);
            Assert.True(namesById.TryGetValue(attack.TargetId!, out var targetName));
            Assert.Contains(targetName!, attack.Description);

            Assert.Contains(attack.Damage.ToString(), attack.Description);
        }
    }

    [Fact]
    public void FloorGenerator_FindFallbackPosition_ReturnsFirstValidFloorTile()
    {
        var method = GetPrivateStaticMethod(typeof(FloorGenerator), "FindFallbackPosition");
        var tiles = new TileType[FloorGenerator.Width * FloorGenerator.Height];
        var playerPos = new GridPos(0, 0);
        var stairsPos = new GridPos(1, 0);

        tiles[playerPos.Y * FloorGenerator.Width + playerPos.X] = TileType.Floor;
        tiles[stairsPos.Y * FloorGenerator.Width + stairsPos.X] = TileType.Floor;
        tiles[2] = TileType.Floor;

        var pos = (GridPos)method.Invoke(null, new object[] { tiles, playerPos, stairsPos })!;
        Assert.Equal(new GridPos(2, 0), pos);
    }

    [Fact]
    public void FloorGenerator_FindFallbackPosition_LastResortUsesAdjacentSpawnTile()
    {
        var method = GetPrivateStaticMethod(typeof(FloorGenerator), "FindFallbackPosition");
        var tiles = new TileType[FloorGenerator.Width * FloorGenerator.Height];
        var playerPos = new GridPos(5, 5);
        var stairsPos = new GridPos(6, 5);

        var pos = (GridPos)method.Invoke(null, new object[] { tiles, playerPos, stairsPos })!;
        Assert.Equal(new GridPos(6, 5), pos);
    }

    [Fact]
    public void FloorGenerator_EnsureAtLeastOneRoom_AddsCentralRoomWhenEmpty()
    {
        var method = GetPrivateStaticMethod(typeof(FloorGenerator), "EnsureAtLeastOneRoom");
        var tiles = new TileType[FloorGenerator.Width * FloorGenerator.Height];
        var rooms = new List<(int x, int y, int w, int h)>();

        method.Invoke(null, new object[] { tiles, rooms });

        Assert.Single(rooms);
        Assert.Equal((FloorGenerator.Width / 4, FloorGenerator.Height / 4, FloorGenerator.Width / 2, FloorGenerator.Height / 2),
            rooms[0]);
        Assert.Equal(TileType.Floor, tiles[(FloorGenerator.Height / 2) * FloorGenerator.Width + (FloorGenerator.Width / 2)]);
    }

    [Fact]
    public void FloorGenerator_EnsureAtLeastOneEnemy_AddsFallbackEnemy()
    {
        var method = GetPrivateStaticMethod(typeof(FloorGenerator), "EnsureAtLeastOneEnemy");
        var tiles = new TileType[FloorGenerator.Width * FloorGenerator.Height];
        var playerPos = new GridPos(0, 0);
        var stairsPos = new GridPos(1, 0);
        tiles[2] = TileType.Floor;

        var creatures = new List<CreatureInstance>();
        var enemyPositions = new Dictionary<string, GridPos>();
        var enemyIds = new List<string>();

        method.Invoke(null, new object?[]
        {
            5,
            tiles,
            playerPos,
            stairsPos,
            new[] { "grubmite" },
            new DeterministicRng(9, 0),
            SpeciesCatalog,
            GambitCatalog,
            100,
            100,
            creatures,
            enemyPositions,
            enemyIds,
        });

        Assert.Single(creatures);
        Assert.Single(enemyIds);
        Assert.Single(enemyPositions);
        Assert.Equal(creatures[0].InstanceId, enemyIds[0]);
        Assert.Equal(new GridPos(2, 0), enemyPositions[creatures[0].InstanceId]);
    }

    [Fact]
    public void FloorGenerator_EnsureAtLeastOneEnemy_AppliesHpAndDamageScaling()
    {
        var method = GetPrivateStaticMethod(typeof(FloorGenerator), "EnsureAtLeastOneEnemy");
        var tiles = new TileType[FloorGenerator.Width * FloorGenerator.Height];
        var playerPos = new GridPos(0, 0);
        var stairsPos = new GridPos(1, 0);
        tiles[2] = TileType.Floor;

        var creatures = new List<CreatureInstance>();
        var enemyPositions = new Dictionary<string, GridPos>();
        var enemyIds = new List<string>();

        method.Invoke(null, new object?[]
        {
            5,
            tiles,
            playerPos,
            stairsPos,
            new[] { "grubmite" },
            new DeterministicRng(9, 0),
            SpeciesCatalog,
            GambitCatalog,
            50,
            80,
            creatures,
            enemyPositions,
            enemyIds,
        });

        Assert.Single(creatures);
        Assert.Equal(80, creatures[0].DamageMultiplierPercent);
        Assert.True(creatures[0].MaxHp < StarterFactory.CreateCreature("grubmite", SpeciesCatalog, GambitCatalog).MaxHp);
        Assert.Equal(creatures[0].MaxHp, creatures[0].CurrentHp);
    }

    private static CreatureInstance Make(string speciesId, string instanceId)
        => StarterFactory.CreateCreature(speciesId, SpeciesCatalog, GambitCatalog) with { InstanceId = instanceId };

    private static EffectContext MakeEffectContext(
        CreatureInstance actor,
        List<CreatureInstance> opponents,
        int targetIndex,
        Dictionary<string, GridPos>? combatPositions = null)
        => new()
        {
            Actor = actor,
            Allies = new List<CreatureInstance> { actor },
            ActorIndex = 0,
            Working = opponents,
            TargetIndex = targetIndex,
            Rng = new DeterministicRng(123, 0),
            Log = [],
            Why = new ActionExplanation("test_gambit", "Test Gambit", "Coverage test", GambitEvent.OnAttack),
            TargetSelectors = TargetSelectors,
            GambitId = "test_gambit",
            GambitName = "Test Gambit",
            CombatPositions = combatPositions,
        };

    private static MethodInfo GetPrivateStaticMethod(Type type, string methodName)
    {
        var method = type.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return method!;
    }

    private static MethodInfo GetNonPublicTypeMethod(string fullTypeName, string methodName)
    {
        var type = typeof(BattleEngine).Assembly.GetType(fullTypeName);
        Assert.NotNull(type);

        var method = type!.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public);
        Assert.NotNull(method);
        return method!;
    }
}
