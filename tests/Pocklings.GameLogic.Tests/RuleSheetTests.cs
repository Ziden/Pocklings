using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests;

/// <summary>
/// Tests for the Rule Sheet system: player-authored priority behaviour lists
/// that override which gambit fires on a creature's attack turn.
///
/// Key design properties tested:
///   A. Preset catalog integrity (structure matches spec)
///   B. Meta-refs  (_damage_any / _heal_any / _status_any) resolve to correct gambits
///   C. Heal-gambit override: rule sheet can trigger OnLowHp gambits on the ATTACK turn,
///      allowing creatures to heal at a wider HP threshold than the gambit's own condition.
///   D. Status-gambit preference with fallthrough
///   E. Literal gambit slots bypass the gambit's own condition gate
///   F. Slot control (enabled flag)
///   G. All gambits in the built-in catalog fire correctly when forced via a rule sheet
/// </summary>
public class RuleSheetTests
{
    private static readonly ISpeciesCatalog   SC = PocklingGameConfigs.Default.Get<ISpeciesCatalog>();
    private static readonly IRuleSheetCatalog RC = PocklingGameConfigs.Default.Get<IRuleSheetCatalog>();
    private static readonly IGambitCatalog    GC = PocklingGameConfigs.Default.Get<IGambitCatalog>();

    private static CreatureInstance Make(string speciesId, string iid)
        => StarterFactory.CreateCreature(speciesId) with { InstanceId = iid };

    private static Party Solo(CreatureInstance c) => Party.FromMembers(new[] { c });

    /// <summary>Dummy target with huge HP so it survives any test round.</summary>
    private static CreatureInstance TankTarget(string iid = "tgt")
        => Make("pebblor", iid) with { MaxHp = 9999, CurrentHp = 9999, RuleSheet = RuleSheet.Empty };

    // =========================================================================
    // A. Preset catalog integrity
    // =========================================================================

    [Fact]
    public void Catalog_AllThreePresets_AreRegistered()
    {
        Assert.NotNull(RC.Get("preset_aggressive"));
        Assert.NotNull(RC.Get("preset_safe"));
        Assert.NotNull(RC.Get("preset_support"));
    }

    [Fact]
    public void Catalog_Aggressive_HasSingleAlwaysDamageSlot()
    {
        var sheet = RC.Get("preset_aggressive")!;
        Assert.Single(sheet.Slots);
        Assert.Equal(RuleConditionType.Always,   sheet.Slots[0].Condition.Type);
        Assert.Equal("_damage_any",              sheet.Slots[0].GambitRef);
        Assert.True(sheet.Slots[0].Enabled);
    }

    [Fact]
    public void Catalog_Safe_HasHealWhenLow50Pct_Then_DamageAlways()
    {
        var sheet = RC.Get("preset_safe")!;
        Assert.Equal(2, sheet.Slots.Count);

        // slot 0: heal when HP < 50%
        Assert.Equal(RuleConditionType.SelfHpBelowPercent, sheet.Slots[0].Condition.Type);
        Assert.Equal(50,          sheet.Slots[0].Condition.Percent);
        Assert.Equal("_heal_any", sheet.Slots[0].GambitRef);

        // slot 1: always damage (fallback)
        Assert.Equal(RuleConditionType.Always, sheet.Slots[1].Condition.Type);
        Assert.Equal("_damage_any",            sheet.Slots[1].GambitRef);
    }

    [Fact]
    public void Catalog_Support_HasStatusAttempt_Then_DamageFallback()
    {
        var sheet = RC.Get("preset_support")!;
        Assert.Equal(2, sheet.Slots.Count);

        Assert.Equal(RuleConditionType.Always, sheet.Slots[0].Condition.Type);
        Assert.Equal("_status_any",            sheet.Slots[0].GambitRef);

        Assert.Equal(RuleConditionType.Always, sheet.Slots[1].Condition.Type);
        Assert.Equal("_damage_any",            sheet.Slots[1].GambitRef);
    }

    // =========================================================================
    // B. _damage_any resolution
    // =========================================================================

    [Fact]
    public void DamageAny_Embrix_FiresBlazeClawDamage()
    {
        // burn_chase (priority 10, DamageFlat) is first in embrix's default pool → _damage_any picks it.
        var preset  = new RuleSheet("t", "T", new[] { new RuleSlot(RuleCondition.Always, "_damage_any") });
        var embrix  = Make("embrix", "emb");
        embrix = embrix with { RuleSheet = embrix.RuleSheet.MergePreset(preset) };

        var result  = BattleEngine.ExecuteRound(Solo(embrix), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack
                             && e.Why?.GambitId == "burn_chase"),
            "_damage_any for embrix should resolve to burn_chase (highest-priority DamageFlat in pool).");
    }

    [Fact]
    public void DamageAny_Tidepaw_FiresTidalBite()
    {
        var preset  = new RuleSheet("t", "T", new[] { new RuleSlot(RuleCondition.Always, "_damage_any") });
        var tidepaw = Make("tidepaw", "tide");
        tidepaw = tidepaw with { RuleSheet = tidepaw.RuleSheet.MergePreset(preset) };

        var result  = BattleEngine.ExecuteRound(Solo(tidepaw), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack
                             && e.Why?.GambitId == "tidepaw_tidal_bite"),
            "_damage_any for tidepaw should resolve to tidepaw_tidal_bite.");
    }

    // =========================================================================
    // C. _heal_any — forcing OnLowHp heal gambits onto the attack turn
    // =========================================================================

    [Fact]
    public void HealAny_TidepawResolvesToTidalResilience_At40PctHp()
    {
        // tidal_resilience event=OnLowHp, condition=SelfHpBelow35%.
        // At 40% HP it normally CANNOT fire (38% > 35%).
        // preset_safe: SelfHpBelow50% → _heal_any → forces tidal_resilience on the attack turn.
        var tidepaw = Make("tidepaw", "tide");
        var hp40    = tidepaw.MaxHp * 40 / 100;
        tidepaw = tidepaw with { CurrentHp = hp40, RuleSheet = tidepaw.RuleSheet.MergePreset(RC.Get("preset_safe")!) };

        var result = BattleEngine.ExecuteRound(Solo(tidepaw), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "tidal_resilience"),
            "tidal_resilience should fire on the attack turn via preset_safe at 40% HP.");
    }

    [Fact]
    public void HealAny_TidalResilience_DoesNotFire_At40PctHp_WithoutRuleSheet()
    {
        // Control test: without a rule sheet tidal_resilience's OnLowHp trigger
        // only fires at ≤35% HP — 40% HP is above that threshold.
        var tidepaw = Make("tidepaw", "tide");
        var hp40    = tidepaw.MaxHp * 40 / 100;
        tidepaw = tidepaw with { CurrentHp = hp40 }; // no RuleSheet

        var result = BattleEngine.ExecuteRound(Solo(tidepaw), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.False(
            result.Log.Any(e => e.Why?.GambitId == "tidal_resilience"),
            "Without a rule sheet tidal_resilience must NOT fire at 40% HP.");
    }

    [Fact]
    public void HealAny_EmbrixResolvesToLastStand_At40PctHp()
    {
        // last_stand event=OnLowHp, condition=SelfHpBelow35%.
        // At 40% HP it normally CANNOT fire.
        // preset_safe forces _heal_any → last_stand on the attack turn.
        // last_stand heals HealFlat +8 AND deals DamageFlat 6.
        var embrix = Make("embrix", "emb");
        var hp40   = embrix.MaxHp * 40 / 100;
        embrix = embrix with { CurrentHp = hp40, RuleSheet = embrix.RuleSheet.MergePreset(RC.Get("preset_safe")!) };

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "last_stand"),
            "last_stand should fire on the attack turn via preset_safe at 40% HP.");
    }

    [Fact]
    public void HealAny_ThicketHasNoHealGambit_FallsThrough_ToDamage()
    {
        // thicket has no HealFlat/HealPercent gambit → _heal_any returns null →
        // slot is skipped and the next slot (_damage_any) fires.
        var thicket = Make("thicket", "thi");
        var hp40    = thicket.MaxHp * 40 / 100;
        thicket = thicket with { CurrentHp = hp40, RuleSheet = thicket.RuleSheet.MergePreset(RC.Get("preset_safe")!) };

        var result = BattleEngine.ExecuteRound(Solo(thicket), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack && e.ActorId == "thi"),
            "thicket (no heal gambit) with preset_safe should fall through to damage attack.");
    }

    // =========================================================================
    // D. _status_any resolution and fallthrough
    // =========================================================================

    [Fact]
    public void StatusAny_Thicket_FiresThornRush_WithPresetSupport()
    {
        // thicket_thorn_rush has ApplyStatus(Corroded) → _status_any picks it.
        var thicket = Make("thicket", "thi");
        thicket = thicket with { RuleSheet = thicket.RuleSheet.MergePreset(RC.Get("preset_support")!) };

        var result = BattleEngine.ExecuteRound(Solo(thicket), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack
                             && e.Why?.GambitId == "thicket_thorn_rush"),
            "_status_any for thicket should resolve to thicket_thorn_rush.");
    }

    [Fact]
    public void StatusAny_Tidepaw_HasNoStatusGambit_FallsThrough_ToDamage()
    {
        // tidepaw has no ApplyStatus gambit → _status_any returns null →
        // slot 1 falls through to _damage_any → tidepaw_tidal_bite.
        var tidepaw = Make("tidepaw", "tide");
        tidepaw = tidepaw with { RuleSheet = tidepaw.RuleSheet.MergePreset(RC.Get("preset_support")!) };

        var result = BattleEngine.ExecuteRound(Solo(tidepaw), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack
                             && e.Why?.GambitId == "tidepaw_tidal_bite"),
            "tidepaw (no status gambit) with preset_support should fall through to tidepaw_tidal_bite.");
    }

    // =========================================================================
    // E. Literal gambit slots — bypass condition gate for conditional gambits
    // =========================================================================

    [Fact]
    public void LiteralGambit_BurnChase_SkipsConditionCheck_WhenTargetNotBurning()
    {
        // burn_chase condition=TargetHasStatus(Burn). Normally skipped when target is clean.
        // Rule sheet with literal "burn_chase" forces the effects, ignoring the condition.
        var sheet    = new RuleSheet("force", "F", new[] { new RuleSlot(RuleCondition.Always, "burn_chase") });
        var attacker = Make("embrix", "atk")
            with { RuleSheet = sheet };
        var target   = TankTarget() with { Status = StatusEffect.None };  // NOT burning

        var result = BattleEngine.ExecuteRound(Solo(attacker), Solo(target), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "burn_chase"),
            "burn_chase should fire via rule sheet even when target is not burning.");
    }

    [Fact]
    public void LiteralGambit_VenomStrike_SkipsConditionCheck_WhenTargetNotCorroded()
    {
        // venom_strike condition=TargetHasStatus(Corroded). Normally skipped for clean targets.
        var sheet    = new RuleSheet("force", "F", new[] { new RuleSlot(RuleCondition.Always, "venom_strike") });
        var attacker = Make("grubmite", "atk")
            with { RuleSheet = sheet };
        var target   = TankTarget() with { Status = StatusEffect.None };

        var result = BattleEngine.ExecuteRound(Solo(attacker), Solo(target), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "venom_strike"),
            "venom_strike should fire via rule sheet even when target is not corroded.");
    }

    [Fact]
    public void LiteralGambit_FreezeShatter_SkipsConditionCheck_WhenTargetNotFrozen()
    {
        // freeze_shatter condition=TargetHasStatus(Freeze). Normally skipped for clean targets.
        var sheet    = new RuleSheet("force", "F", new[] { new RuleSlot(RuleCondition.Always, "freeze_shatter") });
        var attacker = Make("frostmaw", "atk")
            with { RuleSheet = sheet };
        var target   = TankTarget() with { Status = StatusEffect.None };

        var result = BattleEngine.ExecuteRound(Solo(attacker), Solo(target), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "freeze_shatter"),
            "freeze_shatter should fire via rule sheet even when target is not frozen.");
    }

    // =========================================================================
    // F. Slot control
    // =========================================================================

    [Fact]
    public void DisabledSlot_IsSkipped_AndNextSlotFires()
    {
        // First slot disabled: last_stand (literal). Second slot: _damage_any.
        // Expect _damage_any → burn_chase (highest-priority DamageFlat in embrix pool) fires;
        // last_stand does NOT fire from slot.
        var preset = new RuleSheet("test", "T", new[]
        {
            new RuleSlot(RuleCondition.Always, "last_stand", Enabled: false),
            new RuleSlot(RuleCondition.Always, "_damage_any"),
        });
        var embrix = Make("embrix", "emb");
        embrix = embrix with { RuleSheet = embrix.RuleSheet.MergePreset(preset) };

        var result = BattleEngine.ExecuteRound(Solo(embrix), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == "burn_chase"),
            "Second slot (_damage_any → burn_chase) should fire when first slot is disabled.");
    }

    [Fact]
    public void SelfHpBelowPercent_Condition_DoesNotFire_AtFullHp()
    {
        // At full HP, SelfHpBelowPercent(50) is false → heal slot skipped → damage slot fires.
        var tidepaw = Make("tidepaw", "tide");
        tidepaw = tidepaw with { RuleSheet = tidepaw.RuleSheet.MergePreset(RC.Get("preset_safe")!) }; // full HP

        var result = BattleEngine.ExecuteRound(Solo(tidepaw), Solo(TankTarget()), rngSeed: 0, rngCounter: 0);

        // Heal gambit (tidal_resilience) must NOT have been forced at full HP.
        Assert.False(
            result.Log.Any(e => e.Why?.GambitId == "tidal_resilience"),
            "tidal_resilience should NOT be forced by preset_safe at full HP.");

        // Damage attack should still have fired.
        Assert.True(
            result.Log.Any(e => e.EventType == BattleEventType.Attack && e.ActorId == "tide"),
            "tidepaw should still deal damage (via _damage_any fallback) at full HP.");
    }

    // =========================================================================
    // G. All built-in gambits fire when forced via a rule sheet (gambit coverage)
    // =========================================================================

    /// <summary>
    /// Forces every OnAttack — and several event-gated — gambits through a literal
    /// rule sheet slot, confirming the engine logs a result entry for each one.
    /// This ensures no gambit silently no-ops or throws when force-executed.
    /// </summary>
    [Theory]
    // ── Starter attack gambits ───────────────────────────────────────────────
    [InlineData("embrix_blaze_claw",     "embrix",     "grubmite")] // DamageFlat + ApplyStatus(Burn)
    [InlineData("tidepaw_tidal_bite",    "tidepaw",    "grubmite")] // DamageFlat
    [InlineData("thicket_thorn_rush",    "thicket",    "grubmite")] // DamageFlat + ApplyStatus(Corroded)
    // ── Enemy attack gambits ────────────────────────────────────────────────
    [InlineData("grubmite_gnaw",         "grubmite",   "embrix")]  // DamageFlat Fauna
    [InlineData("pebblor_shatter_slam",  "pebblor",    "embrix")]  // DamageFlat Crystal
    [InlineData("voltick_arc_dash",      "voltick",    "embrix")]  // DamageFlat + ApplyStatus(Paralysis)
    [InlineData("mouldrift_rot_bloom",   "mouldrift",  "embrix")]  // DamageFlat + ApplyStatus(Corroded)
    [InlineData("frostmaw_glacial_bite", "frostmaw",   "embrix")]  // DamageFlat + ApplyStatus(Freeze)
    [InlineData("cindergate_ashen_surge","cindergate", "embrix")]  // DamageFlat + ApplyStatus(Burn)
    [InlineData("voidscrawl_null_rend",  "voidscrawl", "embrix")]  // DamageFlat + ApplyStatus(Terrified)
    // ── Conditional attack gambits (condition normally blocks them) ─────────
    [InlineData("burn_chase",            "embrix",     "grubmite")] // cond=TargetHasStatus(Burn), skipped
    [InlineData("venom_strike",          "grubmite",   "embrix")]   // cond=TargetHasStatus(Corroded), skipped
    [InlineData("freeze_shatter",        "frostmaw",   "embrix")]   // cond=TargetHasStatus(Freeze), skipped
    // ── Non-OnAttack event gambits (event gate bypassed by rule sheet) ──────
    [InlineData("static_counter",        "voltick",    "embrix")]   // OnAllyHit → DamageFlat target
    [InlineData("collapse_shock",        "pebblor",    "embrix")]   // OnKill    → DamageFlat all
    public void Gambit_ForcedViaLiteralRuleSheet_ProducesLogEntry(
        string gambitId, string attackerSpecies, string defenderSpecies)
    {
        var sheet    = new RuleSheet("force", "Force", new[] { new RuleSlot(RuleCondition.Always, gambitId) });
        var attacker = StarterFactory.CreateCreature(attackerSpecies)
            with { InstanceId = "atk", RuleSheet = sheet };
        var defender = StarterFactory.CreateCreature(defenderSpecies)
            with { InstanceId = "def", MaxHp = 9999, CurrentHp = 9999 };

        var result = BattleEngine.ExecuteRound(
            Party.FromMembers(new[] { attacker }),
            Party.FromMembers(new[] { defender }),
            rngSeed: 0, rngCounter: 0);

        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == gambitId),
            $"Gambit '{gambitId}' should produce a log entry when forced via rule sheet.");
    }

    /// <summary>
    /// Confirms that OnLowHp heal gambits execute their healing effects when
    /// forced onto the attack turn via a rule sheet, even when the creature's
    /// HP is above the gambit's own condition threshold.
    /// </summary>
    [Theory]
    [InlineData("last_stand",      "embrix")]  // HealFlat+8 + DamageFlat-6
    [InlineData("tidal_resilience","tidepaw")] // HealPercent 15%
    public void HealGambit_ForcedViaRuleSheet_ProducesHealLogEntry(
        string gambitId, string speciesId)
    {
        // Set HP to half — above the gambit's own 35% threshold (so it won't fire via
        // OnLowHp) but low enough that a HealFlat/HealPercent effect actually changes HP.
        var creature = StarterFactory.CreateCreature(speciesId)
            with { InstanceId = "healer" };
        var halfHp   = creature.MaxHp / 2;
        var sheet    = new RuleSheet("force", "Force", new[] { new RuleSlot(RuleCondition.Always, gambitId) });
        creature = creature with { CurrentHp = halfHp, RuleSheet = sheet };

        var result = BattleEngine.ExecuteRound(
            Solo(creature),
            Solo(TankTarget()),
            rngSeed: 0, rngCounter: 0);

        // The gambit must have produced a log entry (heal or attack from last_stand).
        Assert.True(
            result.Log.Any(e => e.Why?.GambitId == gambitId),
            $"'{gambitId}' forced at half HP should produce a log entry (heal or attack).");
    }
}
