using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Commands;

namespace Pocklings.GameLogic.Services;

/// <summary>Floor tile-map generation. Wraps <see cref="Battle.FloorGenerator"/>.</summary>
public interface IFloorLogic
{
    /// <summary>
    /// Generates the full floor: tile map, item placements, and per-room enemy
    /// encounters. The returned <see cref="GeneratedFloor"/> carries a
    /// <see cref="DungeonFloorMap"/> that already contains enemy positions and
    /// enemy creatures for this floor.
    /// </summary>
    GeneratedFloor Generate(int seed, int floor, IGameConfigs configs);
}
