using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

[Obsolete("No longer needed. Followers now act inline in MoveOnFloor.")]
public sealed record TriggerFollowerCombat(string EnemyInstanceId) : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(DungeonRun), typeof(DungeonFloorMap) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
        => throw new NotSupportedException(
            "TriggerFollowerCombat is obsolete. Followers act inline in MoveOnFloor.");
}
