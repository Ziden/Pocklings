using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Deterministic battle engine driven by species gambits (Event -> Effect[]).
/// </summary>
public static class BattleEngine
{
    public static RoundResult ExecuteRound(
        Party playerParty,
        Party enemyParty,
        int rngSeed,
        int rngCounter,
        IGambitCatalog gambitCatalog,
        IEffectHandlerRegistry effectHandlers,
        ITurnPhaseRegistry phaseRegistry,
        IConditionEvaluatorRegistry conditionEvaluators,
        ITargetSelectorRegistry targetSelectors,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null)
    {
        var rng = new DeterministicRng(rngSeed, rngCounter);
        var log    = new List<BattleLogEntry>();
        var frames = new List<RoundFrame>();

        var playerMembers = playerParty.Members.ToList();
        var enemyMembers = enemyParty.Members.ToList();

        var activeFighterIds = new HashSet<string>(
            playerParty.ActiveFighters.Select(c => c.InstanceId));

        var combatants = BuildTurnOrder(playerMembers, enemyMembers, activeFighterIds);

        // Mutable snapshot of positions for this round - shared across all phases.
        var positions = combatPositions is not null
            ? new Dictionary<string, GridPos>(combatPositions)
            : null;

        foreach (var (isPlayer, attackerIndex) in combatants)
        {
            var allies    = isPlayer ? playerMembers : enemyMembers;
            var opponents = isPlayer ? enemyMembers  : playerMembers;

            if (allies[attackerIndex].IsFainted) continue;

            int frameBefore = log.Count;
            if (IsImmobilized(allies, attackerIndex, rng, log))
            {
                if (log.Count > frameBefore)
                    frames.Add(new RoundFrame(log.GetRange(frameBefore, log.Count - frameBefore)));
                continue;
            }

            // Fast-exit: if no viable targets exist before this combatant's turn, stop.
            if (SelectTargetIndex(opponents) < 0) break;

            var ctx = new TurnPhaseContext
            {
                Rng                 = rng,
                Log                 = log,
                GambitCatalog       = gambitCatalog,
                EffectHandlers      = effectHandlers,
                ConditionEvaluators = conditionEvaluators,
                TargetSelectors     = targetSelectors,
                Actor               = allies[attackerIndex],
                Allies              = allies,
                ActorIndex          = attackerIndex,
                Opponents           = opponents,
                TargetIndex         = SelectTargetIndex(opponents),
                CombatPositions     = positions,
            };

            foreach (var phase in phaseRegistry.Phases)
            {
                // Refresh actor from team list (may have been modified by a reactive phase).
                ctx.Actor = ctx.Allies[ctx.ActorIndex];

                if (phase.RequiresLiveTarget)
                {
                    ctx.TargetIndex = SelectTargetIndex(ctx.Opponents);
                    if (ctx.TargetIndex < 0) break;
                }

                phase.Execute(ctx);

                // Write actor back so team list stays in sync.
                ctx.Allies[ctx.ActorIndex] = ctx.Actor;

                if (ctx.Stop) break;
            }

            if (log.Count > frameBefore)
                AddTurnFrames(frames, log, frameBefore);
        }

        int eorBefore = log.Count;
        ApplyEndOfRoundStatus(playerMembers, log);
        ApplyEndOfRoundStatus(enemyMembers, log);
        if (log.Count > eorBefore)
            AddTurnFrames(frames, log, eorBefore);

        return new RoundResult(
            UpdatedPlayerParty: playerParty.WithMembers(playerMembers),
            UpdatedEnemyParty: enemyParty.WithMembers(enemyMembers),
            Log: log,
            RngCounter: rng.Counter)
        {
            CombatPositions = positions,
            Frames = frames,
        };
    }

    /// <summary>Convenience overload that uses the default catalog and engine configuration.</summary>
    public static RoundResult ExecuteRound(
        Party playerParty,
        Party enemyParty,
        int rngSeed,
        int rngCounter)
    {
        var runtime = PocklingGameRuntime.Default;
        return ExecuteRound(playerParty, enemyParty, rngSeed, rngCounter,
            runtime.Configs.Get<IGambitCatalog>(),
            runtime.Logic.Get<IEffectHandlerRegistry>(),
            runtime.Logic.Get<ITurnPhaseRegistry>(),
            runtime.Logic.Get<IConditionEvaluatorRegistry>(),
            runtime.Logic.Get<ITargetSelectorRegistry>());
    }

    /// <summary>
    /// Appends one or two <see cref="RoundFrame"/>s for the entries produced by a
    /// single combatant's turn (or the end-of-round status phase).
    ///
    /// <see cref="BattleEventType.Fainted"/> entries are placed in a separate,
    /// subsequent frame so that the killing-blow animation (attack/status) fully
    /// completes before the faint-shrink animation starts.  This is a sequencing
    /// contract: a creature cannot visually die before the hit lands.
    /// </summary>
    /// <summary>
    /// Resolves one combatant's turn against a grid-adjacent target (dungeon bump combat).
    ///
    /// This is a different execution path from <see cref="ExecuteRound"/>:
    ///   • <see cref="ExecuteRound"/> — full party vs party (hub/arena). No grid.
    ///     Uses <see cref="SelectTargetIndex"/> (lowest-HP enemy) as the default.
    ///   • <see cref="ResolveOneTurn"/> — dungeon step attack. The grid already
    ///     determined <paramref name="adjacentTargetIndex"/> via tile adjacency;
    ///     <see cref="SelectTargetIndex"/> is only a fallback if that creature faints
    ///     mid-turn from a reactive effect before the main phase fires.
    /// </summary>
    internal static List<RoundFrame> ResolveOneTurn(
        int actorIndex,
        bool actorIsPlayer,
        List<CreatureInstance> playerMembers,
        List<CreatureInstance> enemyMembers,
        int adjacentTargetIndex,
        DeterministicRng rng,
        IGambitCatalog gambitCatalog,
        IEffectHandlerRegistry effectHandlers,
        ITurnPhaseRegistry phaseRegistry,
        IConditionEvaluatorRegistry conditionEvaluators,
        ITargetSelectorRegistry targetSelectors,
        Dictionary<string, GridPos>? combatPositions = null)
    {
        var log    = new List<BattleLogEntry>();
        var frames = new List<RoundFrame>();

        var allies    = actorIsPlayer ? playerMembers : enemyMembers;
        var opponents = actorIsPlayer ? enemyMembers  : playerMembers;

        if (actorIndex < 0 || actorIndex >= allies.Count || allies[actorIndex].IsFainted)
            return frames;

        int before = log.Count;
        if (IsImmobilized(allies, actorIndex, rng, log))
        {
            if (log.Count > before) AddTurnFrames(frames, log, before);
            return frames;
        }

        int targetIndex = adjacentTargetIndex >= 0
                       && adjacentTargetIndex < opponents.Count
                       && !opponents[adjacentTargetIndex].IsFainted
            ? adjacentTargetIndex
            : SelectTargetIndex(opponents);
        if (targetIndex < 0) return frames;

        var ctx = new TurnPhaseContext
        {
            Rng                 = rng,
            Log                 = log,
            GambitCatalog       = gambitCatalog,
            EffectHandlers      = effectHandlers,
            ConditionEvaluators = conditionEvaluators,
            TargetSelectors     = targetSelectors,
            Actor               = allies[actorIndex],
            Allies              = allies,
            ActorIndex          = actorIndex,
            Opponents           = opponents,
            TargetIndex         = targetIndex,
            CombatPositions     = combatPositions,
        };

        foreach (var phase in phaseRegistry.Phases)
        {
            ctx.Actor = ctx.Allies[ctx.ActorIndex];
            if (phase.RequiresLiveTarget)
            {
                // Keep the grid-adjacent target for the whole turn.
                // Only fall back to SelectTargetIndex if they fainted mid-turn
                // (e.g. a reactive OnAttacked effect killed them before this phase fired).
                bool adjacentStillLive = adjacentTargetIndex >= 0
                    && adjacentTargetIndex < ctx.Opponents.Count
                    && !ctx.Opponents[adjacentTargetIndex].IsFainted;
                ctx.TargetIndex = adjacentStillLive
                    ? adjacentTargetIndex
                    : SelectTargetIndex(ctx.Opponents);
                if (ctx.TargetIndex < 0) break;
            }
            phase.Execute(ctx);
            ctx.Allies[ctx.ActorIndex] = ctx.Actor;
            if (ctx.Stop) break;
        }

        if (log.Count > before)
            AddTurnFrames(frames, log, before);

        return frames;
    }

    /// <summary>Convenience overload using the default runtime.</summary>
    internal static List<RoundFrame> ResolveOneTurn(
        int actorIndex, bool actorIsPlayer,
        List<CreatureInstance> playerMembers, List<CreatureInstance> enemyMembers,
        int adjacentTargetIndex, DeterministicRng rng,
        Dictionary<string, GridPos>? combatPositions = null)
    {
        var runtime = PocklingGameRuntime.Default;
        return ResolveOneTurn(
            actorIndex, actorIsPlayer, playerMembers, enemyMembers, adjacentTargetIndex, rng,
            runtime.Configs.Get<IGambitCatalog>(),
            runtime.Logic.Get<IEffectHandlerRegistry>(),
            runtime.Logic.Get<ITurnPhaseRegistry>(),
            runtime.Logic.Get<IConditionEvaluatorRegistry>(),
            runtime.Logic.Get<ITargetSelectorRegistry>(),
            combatPositions);
    }

    private static void AddTurnFrames(List<RoundFrame> frames, List<BattleLogEntry> log, int fromIndex)
    {
        var turnEntries = log.GetRange(fromIndex, log.Count - fromIndex);
        var action = turnEntries.Where(e => e.EventType != BattleEventType.Fainted).ToList();
        var faints = turnEntries.Where(e => e.EventType == BattleEventType.Fainted).ToList();
        if (action.Count > 0) frames.Add(new RoundFrame(action));
        if (faints.Count > 0) frames.Add(new RoundFrame(faints));
    }

    private static List<(bool IsPlayer, int Index)> BuildTurnOrder(
        IReadOnlyList<CreatureInstance> players,
        IReadOnlyList<CreatureInstance> enemies,
        HashSet<string>? restrictPlayerIds = null)
    {
        var order = new List<(bool, int)>();
        for (int i = 0; i < players.Count; i++)
        {
            if (restrictPlayerIds is null || restrictPlayerIds.Contains(players[i].InstanceId))
                order.Add((true, i));
        }

        for (int i = 0; i < enemies.Count; i++)
            order.Add((false, i));

        return order;
    }


    internal static int SelectTargetIndex(IReadOnlyList<CreatureInstance> targets)
    {
        int best = -1;
        float ratio = float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].IsFainted) continue;
            float hpRatio = (float)targets[i].CurrentHp / Math.Max(1, targets[i].MaxHp);
            if (hpRatio < ratio)
            {
                ratio = hpRatio;
                best = i;
            }
        }
        return best;
    }

    internal static bool IsLiveTarget(IReadOnlyList<CreatureInstance> targets, int index)
        => index >= 0 && index < targets.Count && !targets[index].IsFainted;

    internal static CreatureInstance ApplyDamageAndLog(
        CreatureInstance attacker,
        CreatureInstance target,
        int damage,
        string? moveId,
        BattleHitFlags hitFlags,
        ActionExplanation? why,
        List<BattleLogEntry> log)
    {
        int dmg = Math.Max(1, damage);
        var updated = target with { CurrentHp = Math.Max(0, target.CurrentHp - dmg) };
        var attackHitFlags = updated.IsFainted
            ? hitFlags | BattleHitFlags.KilledTarget
            : hitFlags;
        var moveLabel = why?.GambitName;
        var description = string.IsNullOrWhiteSpace(moveLabel)
            ? $"{attacker.Nickname} hit {target.Nickname} for {dmg} damage."
            : $"{attacker.Nickname} used {moveLabel} on {target.Nickname} for {dmg} damage.";

        log.Add(new BattleLogEntry(
            BattleEventType.Attack,
            attacker.InstanceId,
            target.InstanceId,
            moveId,
            dmg,
            description,
            attackHitFlags)
        { Why = why, ResultingHp = updated.CurrentHp });

        if (updated.IsFainted)
            updated = OnFainted(updated, log);

        return updated;
    }

    internal static CreatureInstance ApplyStatus(
        CreatureInstance source,
        CreatureInstance target,
        StatusEffect status,
        string? moveId,
        DeterministicRng rng,
        ActionExplanation? why,
        List<BattleLogEntry> log)
    {
        int turns = status is StatusEffect.Sleep or StatusEffect.Freeze ? rng.Next(1, 4) : 0;
        var updated = target with { Status = status, StatusTurnsLeft = turns };

        log.Add(new BattleLogEntry(
            BattleEventType.StatusApplied,
            source.InstanceId,
            updated.InstanceId,
            moveId,
            0,
            StatusEffectProperties.AppliedMessage(updated.Nickname, status),
            BattleHitFlags.StatusApplied)
        { Why = why });

        return updated;
    }

    private static CreatureInstance OnFainted(CreatureInstance target, List<BattleLogEntry> log)
    {
        var updated = target with { Status = StatusEffect.None, StatusTurnsLeft = 0 };
        log.Add(new BattleLogEntry(
            BattleEventType.Fainted,
            target.InstanceId,
            null,
            null,
            0,
            $"{updated.Nickname} fainted!"));
        return updated;
    }

    private static bool IsImmobilized(
        List<CreatureInstance> members,
        int index,
        DeterministicRng rng,
        List<BattleLogEntry> log)
    {
        var c = members[index];

        if (StatusEffectProperties.AlwaysBlocks(c.Status))
        {
            if (StatusEffectProperties.HasTurnCounter(c.Status) && c.StatusTurnsLeft > 0)
            {
                int remaining = c.StatusTurnsLeft - 1;
                members[index] = remaining == 0
                    ? c with { Status = StatusEffect.None, StatusTurnsLeft = 0 }
                    : c with { StatusTurnsLeft = remaining };
            }

            log.Add(new BattleLogEntry(
                BattleEventType.CantMove,
                c.InstanceId,
                null,
                null,
                0,
                StatusEffectProperties.BlockedMessage(c.Nickname, c.Status),
                BattleHitFlags.Blocked));
            return true;
        }

        int chance = StatusEffectProperties.ImmobiliseChance(c.Status);
        if (chance > 0 && rng.Next(100) < chance)
        {
            log.Add(new BattleLogEntry(
                BattleEventType.CantMove,
                c.InstanceId,
                null,
                null,
                0,
                StatusEffectProperties.BlockedMessage(c.Nickname, c.Status),
                BattleHitFlags.Blocked));
            return true;
        }

        return false;
    }

    internal static void ApplyEndOfRoundStatus(List<CreatureInstance> members, List<BattleLogEntry> log)
    {
        for (int i = 0; i < members.Count; i++)
        {
            var c = members[i];
            if (c.IsFainted) continue;

            int n = StatusEffectProperties.EndOfRoundDamageN(c.Status);
            if (n <= 0) continue;

            int statusDmg = Math.Max(1, c.MaxHp / n);
            var updated = c with { CurrentHp = Math.Max(0, c.CurrentHp - statusDmg) };

            log.Add(new BattleLogEntry(
                BattleEventType.StatusDamage,
                c.InstanceId,
                null,
                null,
                statusDmg,
                StatusEffectProperties.DamageMessage(c.Nickname, c.Status, statusDmg),
                BattleHitFlags.DamageOverTime)
            { ResultingHp = updated.CurrentHp });

            if (updated.IsFainted)
                updated = OnFainted(updated, log);

            members[i] = updated;
        }
    }

}

public sealed record RoundResult(
    Party UpdatedPlayerParty,
    Party UpdatedEnemyParty,
    IReadOnlyList<BattleLogEntry> Log,
    int RngCounter
)
{
    /// <summary>
    /// Updated in-combat positions keyed by creature InstanceId.
    /// Null when no positional map was provided to the engine.
    /// </summary>
    public IReadOnlyDictionary<string, GridPos>? CombatPositions { get; init; }

    /// <summary>
    /// Log entries grouped by action.  Each <see cref="RoundFrame"/> contains
    /// entries from one combatant's turn (or the end-of-round status tick) that
    /// should be animated concurrently.  Frames themselves play sequentially.
    /// </summary>
    public IReadOnlyList<RoundFrame> Frames { get; init; } = Array.Empty<RoundFrame>();
}
