using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

[Obsolete("No longer needed. Fainted enemies are removed by MoveOnFloor inline.")]
public sealed record FinishFloorCombat : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(DungeonRun), typeof(DungeonFloorMap), typeof(Party) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
        => throw new NotSupportedException(
            "FinishFloorCombat is obsolete. Enemies are removed inline by MoveOnFloor.");
}
