using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>Starts a new dungeon run beginning at floor 1.</summary>
public sealed record StartDungeonRun(int Seed) : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(DungeonRun) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var run = data.Get<DungeonRun>();

        if (run.IsActive)
            throw new InvalidOperationException("A dungeon run is already in progress.");

        int seed = Seed == 0 ? Environment.TickCount : Seed;

        data.Set(new DungeonRun
        {
            IsActive        = true,
            Status          = RunStatus.Active,
            CurrentFloor    = 1,
            RngSeed         = seed,
            RngCounter      = 0,
        });

        return new CommandOutcome(data, new IDomainEvent[] { new DungeonRunStarted(seed) });
    }
}
