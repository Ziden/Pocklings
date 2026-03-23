namespace Pocklings.GameLogic.Models;

/// <summary>
/// Immutable snapshot of one interactive object on the current floor.
/// Items are embedded in <see cref="DungeonFloorMap.Items"/> and removed when
/// the player steps on them. The item's mechanic and display data are fully
/// described by <see cref="Definition"/>; see <see cref="ItemMeta"/> subtypes.
/// </summary>
public sealed record FloorItem(
    string   Id,
    GridPos  Pos,
    GameItem Definition);
