using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Generates the tile map and per-room enemy encounters for the current floor,
/// then begins Mystery-Dungeon-style free-movement exploration.
///
/// Called when:
///   • the dungeon run starts (after StartDungeonRun), OR
///   • the player descends the stairs (after DescendStairs clears the old map).
/// </summary>
public sealed record StartFloor : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type>
        {
            typeof(DungeonRun),
            typeof(Party),
            typeof(DungeonFloorMap),
        };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var run   = data.Get<DungeonRun>();
        var party = data.Get<Party>();

        if (!run.IsActive)
            throw new InvalidOperationException("No active dungeon run.");

        int floor = run.CurrentFloor;
        int seed  = run.RngSeed;

        // Floor generation now returns the complete floor state in one bundle:
        // tiles, encounters, item placements, and initial enemy positions.
        var generated = logic.Get<IFloorLogic>().Generate(seed, floor, configs);
        var generatedMap = generated.Map;

        var leader = party.GetSlot(Party.LeaderSlot)
            ?? throw new InvalidOperationException("Party leader is missing.");

        var entityPositions = new Dictionary<string, GridPos>(generatedMap.EntityPositions);
        var leaderPos = generatedMap.SpawnPos;
        foreach (var ally in party.Members.Where(c => !c.IsFainted))
            entityPositions[ally.InstanceId] = leaderPos;

        generatedMap = generatedMap.WithPlayerPosition(leader.InstanceId, leaderPos) with
        {
            EntityPositions = entityPositions,
        };

        data.Set(run with { Status = RunStatus.Active });
        data.Set(generatedMap);

        return new CommandOutcome(data, new[] { new FloorStarted(floor) });
    }
}

