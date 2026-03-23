using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>Abandons the current dungeon run. Saves max floor reached and gold earned.</summary>
public sealed record AbandonRun : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(PlayerState), typeof(DungeonRun) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var run    = data.Get<DungeonRun>();
        var player = data.Get<PlayerState>();

        if (!run.IsActive)
            throw new InvalidOperationException("No active dungeon run to abandon.");

        data.Set(player with
        {
            MaxFloorReached    = Math.Max(player.MaxFloorReached, run.CurrentFloor - 1),
            TotalRunsCompleted = player.TotalRunsCompleted + 1
        });

        data.Set(run with
        {
            IsActive         = false,
            Status           = RunStatus.Abandoned,
        });

        return new CommandOutcome(data, new IDomainEvent[] { new DungeonRunAbandoned() });
    }
}
