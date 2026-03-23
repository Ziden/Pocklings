namespace Pocklings.GameLogic.Models;

/// <summary>
/// All log entries produced by one logical action (one combatant's turn,
/// or the end-of-round status tick).  Entries within a frame represent
/// simultaneous events and should be animated concurrently via
/// <c>Task.WhenAll</c>.  Frames themselves play sequentially in round order.
/// </summary>
public sealed record RoundFrame(IReadOnlyList<BattleLogEntry> Entries);
