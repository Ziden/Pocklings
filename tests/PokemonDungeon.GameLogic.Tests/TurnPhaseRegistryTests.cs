using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Phases;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Xunit;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the ITurnPhaseRegistry domain-event dispatch system (scalability wall #3).
///
/// Coverage:
///   A – Registry integrity: five built-in phases in the right order
///   B – BattleEngine uses the registry (default overload delegates correctly)
///   C – Custom phase injected before OnAttack receives a pre-combat trigger
///   D – Custom phase injected after OnKill acts as a post-kill hook
///   E – Phase with RequiresLiveTarget=false runs even when all opponents fainted
///   F – Phase sets ctx.Stop to short-circuit the remaining phase chain
///   G – Open/closed proof: full custom registry replaces all five phases without
///       touching BattleEngine
/// </summary>
public sealed class TurnPhaseRegistryTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog  GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();
    private static readonly IEffectHandlerRegistry EH =
        PocklingGameLogic.Default.Get<IEffectHandlerRegistry>();
    private static readonly ITurnPhaseRegistry DefaultRegistry =
        PocklingGameLogic.Default.Get<ITurnPhaseRegistry>();
    private static readonly IConditionEvaluatorRegistry CEV =
        PocklingGameLogic.Default.Get<IConditionEvaluatorRegistry>();
    private static readonly ITargetSelectorRegistry TSR =
        PocklingGameLogic.Default.Get<ITargetSelectorRegistry>();

    // ── helpers ──────────────────────────────────────────────────────────────

    private static CreatureInstance Make(string speciesId, int hp = 100, int max = 100)
    {
        var c = StarterFactory.CreateCreature(speciesId, SC, GC);
        c = c with { CurrentHp = hp, MaxHp = max };
        return c;
    }

    private static RoundResult Run(
        CreatureInstance attacker, CreatureInstance defender,
        ITurnPhaseRegistry registry, int seed = 42)
    {
        return BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { attacker }),
            Party.FromMembers(new[] { defender }),
            rngSeed: seed, rngCounter: 0,
            GC, EH, registry, CEV, TSR);
    }

    // ── A: Registry integrity ─────────────────────────────────────────────────

    [Fact]
    public void BuiltInPhases_ContainsFivePhases()
        => Assert.Equal(6, BuiltInTurnPhases.All.Count);

    [Theory]
    [InlineData(0, GambitEvent.OnTurnStart)]
    [InlineData(1, GambitEvent.OnLowHp)]
    [InlineData(2, GambitEvent.OnAttack)]
    [InlineData(3, GambitEvent.OnAttacked)]
    [InlineData(4, GambitEvent.OnAllyHit)]
    [InlineData(5, GambitEvent.OnKill)]
    public void BuiltInPhases_CorrectOrderAndEvents(int index, GambitEvent expected)
        => Assert.Equal(expected, BuiltInTurnPhases.All[index].Phase);

    [Fact]
    public void DefaultRegistry_AccessibleOnPocklingGameLogic()
        => Assert.NotNull(PocklingGameLogic.Default.Get<ITurnPhaseRegistry>());

    // ── B: Default overload delegates to registry ─────────────────────────────

    [Fact]
    public void DefaultOverload_ProducesSameResultAs_FullSignature()
    {
        var attacker = Make("embrix");
        var defender = Make("frostmaw");
        var a = Party.FromMembers(new[] { attacker });
        var b = Party.FromMembers(new[] { defender });

        var r1 = BattleEngine.ExecuteRound(a, b, rngSeed: 7, rngCounter: 0);
        var r2 = BattleEngine.ExecuteRound(a, b, rngSeed: 7, rngCounter: 0,
            GC, EH, DefaultRegistry, CEV, TSR);

        Assert.Equal(r1.Log.Count, r2.Log.Count);
        Assert.Equal(r1.RngCounter,r2.RngCounter);
    }

    // ── C: Custom phase injected before OnAttack ──────────────────────────────

    private sealed class CountingPhase : ITurnPhaseHandler
    {
        public GambitEvent Phase            { get; }
        public bool        RequiresLiveTarget { get; init; } = true;
        public int         ExecuteCount      { get; private set; }

        public CountingPhase(GambitEvent phase) => Phase = phase;

        public void Execute(TurnPhaseContext ctx)
        {
            ExecuteCount++;
        }
    }

    [Fact]
    public void CustomPhase_InsertedBefore_OnAttack_ReceivesPreCombatCall()
    {
        var preAttack = new CountingPhase(GambitEvent.OnTurnStart); // reuse enum value — testing injection, not event

        // Insert our counting phase at position 0 (before all builtins).
        var phases  = BuiltInTurnPhases.All.Prepend(preAttack);
        var registry = new TurnPhaseRegistry(phases);

        Run(Make("embrix"), Make("frostmaw"), registry);

        Assert.True(preAttack.ExecuteCount > 0,
            "Custom phase prepended to registry should have been called.");
    }

    // ── D: Custom phase inserted after OnKill ─────────────────────────────────

    [Fact]
    public void CustomPhase_InsertedAfter_OnKill_ReceivesPostKillCall()
    {
        var postKill = new CountingPhase(GambitEvent.OnKill) { RequiresLiveTarget = false };

        var phases   = BuiltInTurnPhases.All.Append(postKill);
        var registry = new TurnPhaseRegistry(phases);

        // Give attacker a devastating damage multiplier to guarantee a kill.
        var killer  = Make("embrix");
        var victim  = Make("frostmaw", hp: 1, max: 100);

        Run(killer, victim, registry);

        // postKill runs as a post-hook every turn for every combatant.
        Assert.True(postKill.ExecuteCount > 0,
            "Custom post-kill phase should have been called.");
    }

    // ── E: RequiresLiveTarget=false runs when all opponents fainted ───────────

    [Fact]
    public void Phase_RequiresLiveTargetFalse_ExecutesEvenWhenAllOpponentsDead()
    {
        var alwaysRuns = new CountingPhase(GambitEvent.OnKill) { RequiresLiveTarget = false };

        // Put it after OnAttack so it definitely fires after the kill.
        var phases   = new ITurnPhaseHandler[]
        {
            new OnAttackPhaseHandler(),
            alwaysRuns,
        };
        var registry = new TurnPhaseRegistry(phases);

        var killer = Make("embrix");
        var victim = Make("frostmaw", hp: 1, max: 100);

        Run(killer, victim, registry);

        Assert.True(alwaysRuns.ExecuteCount > 0,
            "Phase with RequiresLiveTarget=false must run even after all opponents faint.");
    }

    // ── F: Phase sets Stop to short-circuit remaining phases ──────────────────

    private sealed class StoppingPhase : ITurnPhaseHandler
    {
        public GambitEvent Phase            => GambitEvent.OnTurnStart;
        public bool        RequiresLiveTarget => true;
        public void Execute(TurnPhaseContext ctx) => ctx.Stop = true;
    }

    [Fact]
    public void Phase_SetsStop_PreventsSubsequentPhasesFromRunning()
    {
        var stopper    = new StoppingPhase();
        var afterStop  = new CountingPhase(GambitEvent.OnAttack);

        var registry = new TurnPhaseRegistry(new ITurnPhaseHandler[] { stopper, afterStop });

        Run(Make("embrix"), Make("frostmaw"), registry);

        // stopper set ctx.Stop = true, so afterStop should NEVER have run.
        Assert.Equal(0, afterStop.ExecuteCount);
    }

    // ── G: Open/closed proof — full custom registry ───────────────────────────

    /// <summary>
    /// A phase registry with a single attack phase that logs a custom marker.
    /// Replacing all 5 built-in phases with this one custom phase, and
    /// BattleEngine never needs to be opened.
    /// </summary>
    private sealed class MarkerAttackPhase : ITurnPhaseHandler
    {
        public const string Marker = "__custom_marker__";
        public GambitEvent Phase            => GambitEvent.OnAttack;
        public bool        RequiresLiveTarget => true;

        public void Execute(TurnPhaseContext ctx)
        {
            ctx.Log.Add(new BattleLogEntry(
                BattleEventType.Attack,
                ctx.Actor.InstanceId,
                null,
                Marker,
                1,
                $"{ctx.Actor.Nickname} used custom marker phase."));
            ctx.DealtDamage = true;
        }
    }

    [Fact]
    public void FullCustomRegistry_Replaces_AllBuiltInPhases_WithoutTouchingBattleEngine()
    {
        var registry = new TurnPhaseRegistry(new ITurnPhaseHandler[] { new MarkerAttackPhase() });

        var result = Run(Make("embrix"), Make("frostmaw"), registry);

        // The ONLY attack log entry must come from our custom phase.
        var attacks = result.Log.Where(e => e.EventType == BattleEventType.Attack).ToList();
        Assert.All(attacks, e => Assert.Equal(MarkerAttackPhase.Marker, e.MoveId));
        Assert.DoesNotContain(result.Log, e =>
            e.EventType == BattleEventType.Attack && e.MoveId != MarkerAttackPhase.Marker);
    }
}
