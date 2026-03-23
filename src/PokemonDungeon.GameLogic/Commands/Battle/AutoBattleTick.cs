using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

[Obsolete("Use MoveOnFloor instead. Combat is now resolved per floor tick.")]
public sealed record AutoBattleTick : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(Party), typeof(DungeonRun), typeof(DungeonFloorMap) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
        => throw new NotSupportedException(
            "AutoBattleTick is obsolete. Combat is now resolved inline by MoveOnFloor.");
}
