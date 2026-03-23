using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Dungeon content generation. Wraps <see cref="Battle.DungeonGenerator"/>.</summary>
public interface IDungeonLogic
{
    Party GenerateEnemyParty(int floor, int seed, IGameConfigs configs);
    int   GoldRewardForFloor(int floor);
}
