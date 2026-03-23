using Pocklings.GameLogic.Models;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Evaluates whether a captured enemy's bond-hook condition is satisfied at the
/// moment of defeat.  All checks are pure: no side effects, no I/O.
/// </summary>
public static class BondHookEvaluator
{
    /// <summary>
    /// Returns <c>true</c> if <paramref name="hook"/> is satisfied given the
    /// current combat snapshot.
    /// </summary>
    /// <param name="hook">Bond-hook condition for the enemy's species.</param>
    /// <param name="enemy">The defeated enemy creature instance.</param>
    /// <param name="playerMembers">All player-side members (including fainted).</param>
    /// <param name="party">Player party (used for the species-already-present check).</param>
    /// <param name="positions">Current entity positions keyed by InstanceId.</param>
    /// <param name="roundFrames">All battle frames from this floor tick.</param>
    public static bool IsMet(
        BondHookCondition hook,
        CreatureInstance enemy,
        List<CreatureInstance> playerMembers,
        Party party,
        Dictionary<string, GridPos> positions,
        IReadOnlyList<RoundFrame> roundFrames)
    {
        return hook switch
        {
            BondHookCondition.None => false,

            BondHookCondition.EnemyHasBurn
                => enemy.Status == StatusEffect.Burn,

            BondHookCondition.GentleKill
                => WasKilledGently(enemy.InstanceId, roundFrames),

            BondHookCondition.EnemyHasCorroded
                => enemy.Status == StatusEffect.Corroded,

            BondHookCondition.LargeParty
                => playerMembers.Count(p => !p.IsFainted) >= 3,

            BondHookCondition.AlreadyHasSameSpecies
                => party.Members.Any(m => m.SpeciesId == enemy.SpeciesId),

            BondHookCondition.EnemyNearAlly
                => IsAdjacentToPlayerAlly(enemy.InstanceId, playerMembers, positions),

            BondHookCondition.EnemyWasKnockedBack
                => WasKnockedBack(enemy.InstanceId, roundFrames),

            BondHookCondition.EnemyHasAnyStatus
                => enemy.Status != StatusEffect.None,

            BondHookCondition.LeaderHealthy
                => LeaderIsHealthy(playerMembers),

            BondHookCondition.EnemyHasFreeze
                => enemy.Status == StatusEffect.Freeze,

            BondHookCondition.LeaderBlooded
                => LeaderIsBlooded(playerMembers),

            BondHookCondition.SoloPlayer
                => playerMembers.Count(p => !p.IsFainted) == 1,

            _ => false,
        };
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    /// <summary>True if any attack entry targeting the enemy this round dealt ≤1 damage.</summary>
    private static bool WasKilledGently(string enemyId, IReadOnlyList<RoundFrame> frames)
        => frames.SelectMany(f => f.Entries).Any(e =>
            e.TargetId == enemyId &&
            e.EventType == BattleEventType.Attack &&
            e.Damage <= 1);

    /// <summary>True if a non-self Move entry targeting the enemy exists (knockback/pull).</summary>
    private static bool WasKnockedBack(string enemyId, IReadOnlyList<RoundFrame> frames)
        => frames.SelectMany(f => f.Entries).Any(e =>
            e.TargetId == enemyId &&
            e.EventType == BattleEventType.Move &&
            e.ActorId != enemyId);

    private static bool IsAdjacentToPlayerAlly(
        string enemyId,
        List<CreatureInstance> playerMembers,
        Dictionary<string, GridPos> positions)
    {
        if (!positions.TryGetValue(enemyId, out var enemyPos)) return false;
        return playerMembers.Any(p =>
            !p.IsFainted &&
            positions.TryGetValue(p.InstanceId, out var pPos) &&
            enemyPos.ManhattanTo(pPos) <= 1);
    }

    private static bool LeaderIsHealthy(List<CreatureInstance> playerMembers)
    {
        var leader = playerMembers.FirstOrDefault(p => !p.IsFainted);
        return leader is not null && leader.MaxHp > 0 && leader.CurrentHp * 2 > leader.MaxHp;
    }

    private static bool LeaderIsBlooded(List<CreatureInstance> playerMembers)
    {
        var leader = playerMembers.FirstOrDefault(p => !p.IsFainted);
        return leader is not null && leader.MaxHp > 0 && leader.CurrentHp * 2 <= leader.MaxHp;
    }
}
