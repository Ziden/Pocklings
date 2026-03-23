using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient.Presentation.RuleSheetEditor;

/// <summary>
/// Pure C# presenter for the gambit-viewer screen.
///
/// Translates a <see cref="CreatureInstance"/> + <see cref="IGambitCatalog"/> into
/// a fully-serialisable <see cref="RuleSheetUiState"/> — no Godot types involved.
/// All display logic (condition text, effect text, meta labels) lives here
/// so it can be unit-tested without the engine.
/// </summary>
public sealed class RuleSheetPresenter
{
    private readonly IGambitCatalog _gambitCatalog;

    public RuleSheetPresenter(IGameConfigs configs)
    {
        _gambitCatalog = configs.Get<IGambitCatalog>();
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public RuleSheetUiState BuildState(GameData? state, string? instanceId)
    {
        if (state == null || string.IsNullOrWhiteSpace(instanceId))
            return new RuleSheetUiState("Gambits", Array.Empty<GambitCardViewModel>(), "No creature selected.");

        var creature = FindCreature(state, instanceId);
        if (creature == null)
            return new RuleSheetUiState("Gambits", Array.Empty<GambitCardViewModel>(), "Creature not found.");

        if (creature.RuleSheet.Slots.Count == 0)
            return new RuleSheetUiState($"Gambits: {creature.Nickname}",
                Array.Empty<GambitCardViewModel>(), "No gambits configured.");

        return new RuleSheetUiState($"Gambits: {creature.Nickname}", BuildCards(creature));
    }

    // ── Internal ──────────────────────────────────────────────────────────────

    private static CreatureInstance? FindCreature(GameData state, string instanceId)
    {
        var party = state.Get<Party>();
        for (int i = 0; i < Party.TotalSlots; i++)
        {
            var c = party.GetSlot(i);
            if (c?.InstanceId == instanceId) return c;
        }
        return null;
    }

    private IReadOnlyList<GambitCardViewModel> BuildCards(CreatureInstance creature)
    {
        var result = new List<GambitCardViewModel>();

        // Sheet slots are in execution order; skip meta-ref slots.
        int shownIndex = 0;
        foreach (var slot in creature.RuleSheet.Slots)
        {
            if (slot.GambitRef.StartsWith('_')) continue;
            var g = _gambitCatalog.Get(slot.GambitRef);
            if (g.Id == "none") continue;
            result.Add(new GambitCardViewModel(
                Index:         shownIndex + 1,   // 1-based
                Name:          g.Name,
                EventLabel:    FormatEvent(g.Event),
                ConditionText: FormatCondition(g),
                ActionText:    FormatAction(g),
                MetaText:      FormatMeta(g),
                Description:   string.IsNullOrWhiteSpace(g.Description) ? null : g.Description));
            shownIndex++;
        }

        return result;
    }

    // ── Display formatters (pure functions, public for tests) ─────────────────

    public static string FormatEvent(GambitEvent ev) => ev switch
    {
        GambitEvent.OnTurnStart => "Turn Start",
        GambitEvent.OnAttack    => "On Attack",
        GambitEvent.OnAttacked  => "On Attacked",
        GambitEvent.OnMove      => "On Move",
        GambitEvent.OnAllyHit   => "Ally Hit",
        GambitEvent.OnKill      => "On Kill",
        GambitEvent.OnLowHp     => "Low HP",
        _                       => ev.ToString()
    };

    public static string FormatCondition(GambitDefinition gambit)
    {
        if (gambit.ConditionGroup is { Clauses.Count: > 0 } group)
            return FormatConditionGroup(group);
        return FormatConditionClause(gambit.Condition);
    }

    public static string FormatConditionGroup(ConditionGroup group)
    {
        var parts = new List<string>(group.Clauses.Count);
        foreach (var clause in group.Clauses)
            parts.Add(FormatConditionClause(clause));

        if (parts.Count == 0)
            return "🔁 Always";

        return group.Combinator switch
        {
            ConditionCombinator.All  => string.Join(" AND ", parts),
            ConditionCombinator.Any  => string.Join(" OR ", parts),
            ConditionCombinator.None => $"NOT ({string.Join(" OR ", parts)})",
            _                        => string.Join(" ", parts)
        };
    }

    public static string FormatConditionClause(GambitCondition condition) => condition.Type switch
    {
        GambitConditionType.Always            => "🔁 Always",
        GambitConditionType.SelfHpBelowPercent => $"❤️ Self HP <= {condition.Percent}%",
        GambitConditionType.TargetHasStatus   => $"🎯 When enemy {condition.StatusFilter?.ToString() ?? "status"}",
        GambitConditionType.EnemyNear         => condition.Percent <= 1
            ? "⚔️ Enemy near"
            : $"⚔️ Enemy within {condition.Percent} tiles",
        GambitConditionType.EnemyFar          => condition.Percent <= 2
            ? "👁️ Enemy far"
            : $"👁️ Enemy {condition.Percent}+ tiles away",
        GambitConditionType.EnemyAtDistance   => $"📏 Enemy at {condition.Percent} tiles",
        _                                     => condition.Type.ToString()
    };

    public static string FormatAction(GambitDefinition gambit)
    {
        if (gambit.Effects.Count == 0)
            return "⏸ No action";

        var parts = new List<string>(gambit.Effects.Count);
        foreach (var effect in gambit.Effects)
            parts.Add(FormatEffect(effect));

        return parts.Count == 0 ? "⏸ No action" : string.Join(" + ", parts);
    }

    public static string FormatEffect(GambitEffect effect) => effect.Type switch
    {
        GambitEffectType.DamageFlat        => effect.Value > 0
            ? $"⚔️ {effect.Value}{TargetSuffix(effect.Target)}"
            : $"⚔️ hit{TargetSuffix(effect.Target)}",
        GambitEffectType.ApplyStatus       => $"✨ Inflict {effect.Status?.ToString() ?? "status"}{TargetSuffix(effect.Target)}{ChanceSuffix(effect.ChancePercent)}",
        GambitEffectType.HealFlat          => effect.Value > 0
            ? $"💚 Heal{TargetSuffix(effect.Target)} ({effect.Value})"
            : $"💚 Heal{TargetSuffix(effect.Target)}",
        GambitEffectType.HealPercent       => effect.Value > 0
            ? $"💚 Heal{TargetSuffix(effect.Target)} ({effect.Value}%)"
            : $"💚 Heal{TargetSuffix(effect.Target)}",
        GambitEffectType.Knockback         => $"↩️ Push back{TargetSuffix(effect.Target)}",
        GambitEffectType.Pull              => $"🪝 Pull closer{TargetSuffix(effect.Target)}",
        GambitEffectType.MoveToward        => $"🏃 Move closer{TargetSuffix(effect.Target)}",
        GambitEffectType.MaintainDistance  => effect.Value > 0
            ? $"↔️ Keep {effect.Value}-tile distance{TargetSuffix(effect.Target)}"
            : $"↔️ Keep distance{TargetSuffix(effect.Target)}",
        _                                  => effect.Type.ToString()
    };

    public static string TargetSuffix(GambitEffectTarget target) => target switch
    {
        GambitEffectTarget.Self           => " self",
        GambitEffectTarget.Target         => string.Empty,
        GambitEffectTarget.AllOpponents   => " all enemies",
        GambitEffectTarget.AllAllies      => " all allies",
        GambitEffectTarget.LowestHpAlly   => " lowest-HP ally",
        GambitEffectTarget.RandomEnemy    => " random enemy",
        GambitEffectTarget.HighestHpEnemy => " highest-HP enemy",
        _                                 => string.Empty
    };

    public static string FormatMeta(GambitDefinition gambit)
    {
        string priority      = gambit.Priority == 0 ? "Priority: normal" : $"Priority: {gambit.Priority}";
        string chainBehavior = gambit.Exclusive ? "Stops further gambits on trigger" : "Can chain with later gambits";
        return $"{priority} | {chainBehavior}";
    }

    private static string ChanceSuffix(int chancePercent)
        => chancePercent >= 100 ? string.Empty : $" ({chancePercent}%)";
}
