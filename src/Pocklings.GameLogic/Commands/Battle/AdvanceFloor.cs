using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Advances to the next floor after the current wave has been cleared.
/// Awards gold and updates run progression.
/// </summary>
public sealed record AdvanceFloor : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(PlayerState), typeof(DungeonRun) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var run    = data.Get<DungeonRun>();
        var player = data.Get<PlayerState>();

        if (!run.IsActive || run.Status != RunStatus.Won)
            throw new InvalidOperationException("Can only advance floor when wave is cleared.");

        var dungeon    = logic.Get<IDungeonLogic>();
        int newFloor   = run.CurrentFloor + 1;
        int goldEarned = dungeon.GoldRewardForFloor(run.CurrentFloor);

        int newMaxFloor = Math.Max(player.MaxFloorReached, run.CurrentFloor);

        data.Set(run with
        {
            Status            = RunStatus.Active,
            CurrentFloor      = newFloor,
            GoldEarnedThisRun = run.GoldEarnedThisRun + goldEarned
        });

        data.Set(player with
        {
            Gold            = player.Gold + goldEarned,
            MaxFloorReached = newMaxFloor,
        });

        return new CommandOutcome(data, new IDomainEvent[] { new FloorAdvanced(newFloor) });
    }
}
