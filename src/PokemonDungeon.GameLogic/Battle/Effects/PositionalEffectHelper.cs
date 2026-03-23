using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle.Effects;

/// <summary>
/// Shared helpers for positional effect handlers that mutate
/// <see cref="EffectContext.CombatPositions"/>.
/// </summary>
internal static class PositionalEffectHelper
{
    /// <summary>
    /// Returns a unit step from <paramref name="from"/> toward <paramref name="to"/>
    /// along the dominant axis (larger of |dx|, |dy|; X preferred on tie).
    /// </summary>
    public static GridPos StepToward(GridPos from, GridPos to)
    {
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (dx == 0 && dy == 0) return from;

        // Move along dominant axis only (cardinal movement).
        if (Math.Abs(dx) >= Math.Abs(dy))
            return new GridPos(from.X + Math.Sign(dx), from.Y);
        return new GridPos(from.X, from.Y + Math.Sign(dy));
    }

    /// <summary>
    /// Returns a unit step from <paramref name="from"/> away from <paramref name="reference"/>.
    /// </summary>
    public static GridPos StepAway(GridPos from, GridPos reference)
    {
        int dx = from.X - reference.X;
        int dy = from.Y - reference.Y;
        if (dx == 0 && dy == 0) return new GridPos(from.X + 1, from.Y); // arbitrary push East

        if (Math.Abs(dx) >= Math.Abs(dy))
            return new GridPos(from.X + Math.Sign(dx), from.Y);
        return new GridPos(from.X, from.Y + Math.Sign(dy));
    }

    /// <summary>
    /// Logs a positional movement entry.
    /// </summary>
    public static void LogMove(
        string actorId, GridPos moveTo, string description, List<BattleLogEntry> log)
    {
        log.Add(new BattleLogEntry(
            BattleEventType.Move,
            actorId, null, null, 0, description)
        {
            MoveTo = moveTo,
        });
    }
}
