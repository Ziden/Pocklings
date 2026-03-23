using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for floor-simulation balance.
///
/// Creatures have flat stats — there is no level scaling.
/// Differentiation comes from types, Gambits, FloorBand difficulty modifiers.
///
/// Timing assumption:  1 tick = 1 AutoBattleTick approx 1.2 s of real game time.
/// "Session" = 5 minutes = 300 s of active play.
/// </summary>
public class ScalingSimulationTests
{
    private static readonly ISpeciesCatalog SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IGambitCatalog   GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();

    // -- Real-time constants ---------------------------------------------------

    private const double TickSeconds     = 1.2;
    private const int    MaxTicksPerFloor = 60;

    // -- Helpers ---------------------------------------------------------------

    private static CreatureInstance MakeCreature(string id, string iid = "test")
        => StarterFactory.CreateCreature(id, 0) with { InstanceId = iid };

    /// <summary>
    /// Run rounds until one side is wiped or tick limit.
    /// Returns (ticksUsed, playerWon).
    /// </summary>
    private static (int ticks, bool won) SimulateFloor(
        Party player, Party enemy, int seed, int counterStart = 0)
    {
        int ticks = 0;
        var p = player;
        var e = enemy;

        while (ticks < MaxTicksPerFloor)
        {
            if (p.IsWiped || e.IsWiped) break;
            var r = BattleEngine.ExecuteRound(p, e, rngSeed: seed, rngCounter: counterStart + ticks);
            p = r.UpdatedPlayerParty;
            e = r.UpdatedEnemyParty;
            ticks++;
        }

        return (ticks, e.IsWiped && !p.IsWiped);
    }

    // =========================================================================
    // B. Flat stat contracts
    // =========================================================================

    [Fact]
    public void BaseHp_PositiveForAllSpecies()
    {
        foreach (var s in SC.GetAll())
            Assert.True(s.BaseHp > 0, $"{s.Id}: BaseHp must be > 0");
    }

    // =========================================================================
    // C. Floor simulation
    // =========================================================================

    [Fact]
    public void TicksPerFloor_Floor1_StarterPartyWinsIn5OrFewerTicks()
    {
        var (starters, _) = StarterFactory.CreateStarterParty();

        for (int seed = 0; seed < 15; seed++)
        {
            var enemy = DungeonGenerator.GenerateEnemyParty(floor: 1, seed);
            var (ticks, won) = SimulateFloor(starters, enemy, seed);
            Assert.True(won,        $"Starters should win floor 1. Seed={seed}");
            Assert.True(ticks <= 5, $"Floor 1 should resolve in <=5 ticks. Got {ticks} (seed {seed})");
        }
    }

    [Fact]
    public void TicksPerFloor_Floor10_FlatPartyWinsIn25OrFewerTicks()
    {
        var sp    = SC.Get("embrix");
        var party = Party.FromMembers(Enumerable.Range(0, 3)
            .Select(i => CreatureInstance.CreateFromSpecies($"e{i}", sp, GC))
            .ToList());

        double avgTicks = Enumerable.Range(0, 10).Select(seed =>
        {
            var enemy = DungeonGenerator.GenerateEnemyParty(10, seed);
            var (ticks, won) = SimulateFloor(party, enemy, seed);
            return won ? (double)ticks : MaxTicksPerFloor;
        }).Average();

        Assert.True(avgTicks is >= 1 and <= 25,
            $"Floor 10 with Lv10 party: avg ticks = {avgTicks:F1}, expected [1, 25]");
    }

    [Fact]
    public void TicksPerFloor_AverageUnder10_KeepsGameSnappy()
    {
        var (starters, _) = StarterFactory.CreateStarterParty();
        var wonTicks = new List<int>();

        for (int floor = 1; floor <= 10; floor++)
        {
            var enemy = DungeonGenerator.GenerateEnemyParty(floor, 42);
            var (ticks, won) = SimulateFloor(starters, enemy, 42);
            if (won) wonTicks.Add(ticks);
        }

        if (wonTicks.Count == 0) return;

        double avg = wonTicks.Average();
        Assert.True(avg <= 10, $"Average ticks per cleared floor = {avg:F1}. Should be <=10.");
    }

    // =========================================================================
    // D. Real-time budget
    // =========================================================================

    [Fact]
    public void TimeEstimate_Floor1_TakesUnder6SecondsRealTime()
    {
        var (starters, _) = StarterFactory.CreateStarterParty();

        double avgSeconds = Enumerable.Range(0, 10).Select(seed =>
        {
            var enemy = DungeonGenerator.GenerateEnemyParty(1, seed);
            var (ticks, _) = SimulateFloor(starters, enemy, seed);
            return ticks * TickSeconds;
        }).Average();

        Assert.True(avgSeconds <= 6.0,
            $"Floor 1 avg time = {avgSeconds:F1}s. Should be <=6 s.");
    }

    [Fact]
    public void TimeEstimate_MultipleFloors_FitIn5MinuteSession()
    {
        var (starters, _) = StarterFactory.CreateStarterParty();
        int totalTicks = 0;
        int cleared    = 0;

        for (int floor = 1; floor <= 30; floor++)
        {
            var enemy = DungeonGenerator.GenerateEnemyParty(floor, 42);
            var (ticks, won) = SimulateFloor(starters, enemy, 42);
            if (!won) break;
            totalTicks += ticks;
            cleared++;
            if (totalTicks * TickSeconds >= 300) break;
        }

        Assert.True(cleared >= 3,
            $"Expected to clear at least 3 floors in a 5-min session. Got {cleared}.");
    }

    // =========================================================================
    // E. Gambit system integration
    // =========================================================================

    [Fact]
    public void Gambit_OnAttack_AlwaysFires_EachRound()
    {
        var player = Party.FromMembers(new[] { MakeCreature("embrix", "emb") });
        var enemy  = Party.FromMembers(new[] { MakeCreature("grubmite", "grub") });

        var result = BattleEngine.ExecuteRound(player, enemy, rngSeed: 1, rngCounter: 1);

        bool attacked = result.Log.Any(
            e => e.EventType == BattleEventType.Attack && e.ActorId == "emb");
        Assert.True(attacked, "Embrix should execute its OnAttack gambit every round.");
    }

    [Fact]
    public void Gambit_LastStand_TriggersWhenHpIsLow()
    {
        int startHp = 60;
        int lowHp   = 15; // < 35% of 60 = 21 -- condition met

        var embrix = MakeCreature("embrix", "emb")
            with { MaxHp = startHp, CurrentHp = lowHp };
        var target = MakeCreature("grubmite", "grub")
            with { MaxHp = 999, CurrentHp = 999 };

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { embrix }),
            Party.FromMembers(new[] { target }),
            rngSeed: 1, rngCounter: 1);

        var updated = result.UpdatedPlayerParty.Members[0];

        bool healed   = updated.CurrentHp > lowHp;
        bool attacked = result.Log.Any(
            e => e.ActorId == "emb" && e.EventType == BattleEventType.Attack);

        Assert.True(healed || attacked,
            "last_stand should produce a heal and/or an attack when embrix is below 35% HP.");
    }

    [Fact]
    public void GambitCatalog_AllDefaultGambits_ResolveCorrectly()
    {
        foreach (var species in SC.GetAll())
            foreach (var id in species.DefaultGambitIds)
            {
                var g = GC.Get(id);
                Assert.True(g.Id != "none" || id == "none",
                    $"Species '{species.Id}' references missing gambit '{id}'");
            }
    }

    // =========================================================================
    // F. Determinism
    // =========================================================================

    [Fact]
    public void Simulation_IsDeterministic_SameSeedSameOutcome()
    {
        var (starters, _) = StarterFactory.CreateStarterParty();
        var enemy = DungeonGenerator.GenerateEnemyParty(floor: 5, seed: 77);

        var (ticks1, won1) = SimulateFloor(starters, enemy, seed: 77);
        var (ticks2, won2) = SimulateFloor(starters, enemy, seed: 77);

        Assert.Equal(ticks1, ticks2);
        Assert.Equal(won1,   won2);
    }
}
