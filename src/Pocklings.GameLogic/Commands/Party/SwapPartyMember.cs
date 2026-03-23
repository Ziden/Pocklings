using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Swaps a creature between the active party slot and a roster position.
/// The party slot creature moves to the roster; the roster creature takes its slot.
/// Only allowed outside an active battle run.
/// </summary>
public sealed record SwapPartyMember(int PartySlot, string RosterCreatureId) : IGameCommand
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

        // Map the flat party-member index to its actual grid-slot position
        var occupied = party.Grid
            .Select((c, i) => (Creature: c, GridIndex: i))
            .Where(x => x.Creature != null)
            .ToList();

        if (PartySlot < 0 || PartySlot >= occupied.Count)
            throw new ArgumentOutOfRangeException(nameof(PartySlot), "Invalid party slot.");

        int actualGridIndex = occupied[PartySlot].GridIndex;
        var evicted         = party.Grid[actualGridIndex]!;

        var roster    = rosterData.Creatures.ToList();
        int rosterIdx = roster.FindIndex(c => c.InstanceId == RosterCreatureId);
        if (rosterIdx < 0)
            throw new InvalidOperationException($"Creature '{RosterCreatureId}' not found in roster.");

        var fromRoster    = roster[rosterIdx];
        roster[rosterIdx] = evicted;

        data.Set(party.WithSlot(actualGridIndex, fromRoster));
        data.Set(rosterData with { Creatures = roster });

        return CommandOutcome.Pure(data);
    }
}
