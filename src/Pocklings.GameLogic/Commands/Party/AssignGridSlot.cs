using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Assigns a creature from the roster to a specific 3x3 grid slot (0-8).
/// The creature previously in that slot (if any) goes back to the roster.
/// Slot index is row-major: slotIndex = row*3 + col.
/// Only allowed outside an active battle.
/// </summary>
public sealed record AssignGridSlot(int SlotIndex, string? RosterInstanceId) : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(DungeonRun), typeof(Party), typeof(Roster) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var dungeonRun = data.Get<DungeonRun>();
        var party      = data.Get<Party>();
        var rosterData = data.Get<Roster>();

        if (dungeonRun.IsInBattle)
            throw new InvalidOperationException("Cannot manage party during an active battle.");

        if (SlotIndex < 0 || SlotIndex >= Party.TotalSlots)
            throw new ArgumentOutOfRangeException(nameof(SlotIndex),
                $"Slot index must be 0-{Party.TotalSlots - 1}.");

        var grid   = party.Grid.ToArray();
        var roster = rosterData.Creatures.ToList();

        // Eject current occupant back to roster
        var evicted = grid[SlotIndex];
        if (evicted != null)
            roster.Add(evicted);

        // Place requested creature (null = just clear the slot)
        CreatureInstance? toPlace = null;
        if (RosterInstanceId != null)
        {
            int rosterIdx = roster.FindIndex(c => c.InstanceId == RosterInstanceId);
            if (rosterIdx < 0)
                throw new InvalidOperationException(
                    $"Creature '{RosterInstanceId}' not found in roster.");

            toPlace = roster[rosterIdx];
            roster.RemoveAt(rosterIdx);
        }

        grid[SlotIndex] = toPlace;

        data.Set(party with { Grid = grid });
        data.Set(rosterData with { Creatures = roster });

        return CommandOutcome.Pure(data);
    }
}
