namespace Pocklings.GameLogic.Models;

/// <summary>
/// Holds everything produced by <see cref="Battle.FloorGenerator.Generate"/>:
/// the full floor map snapshot, including enemy party and entity positions.
/// </summary>
public sealed record GeneratedFloor(DungeonFloorMap Map);
