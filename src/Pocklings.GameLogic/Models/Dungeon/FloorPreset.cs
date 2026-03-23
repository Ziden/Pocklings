namespace Pocklings.GameLogic.Models;

/// <summary>
/// Content type for a single authored room in a <see cref="FloorPreset"/>.
/// </summary>
public enum FloorRoomContent
{
    /// <summary>Nothing in this room — used as a movement-teaching intro room.</summary>
    Empty,
    /// <summary>Player spawns here at the start of the floor.</summary>
    PlayerSpawn,
    /// <summary>A single enemy creature encounter. <see cref="FloorPresetRoom.SpeciesId"/> must be set.</summary>
    Encounter,
    /// <summary>Stairs tile leading to the next floor.</summary>
    Stairs,
    /// <summary>A floor item (healing herb by default).</summary>
    Item,
}

/// <summary>
/// One authored room in a <see cref="FloorPreset"/>.
/// Rooms are connected in list order by L-shaped corridors.
/// </summary>
public sealed record FloorPresetRoom
{
    /// <summary>Left edge column (0-based).</summary>
    public int X { get; init; }
    /// <summary>Top edge row (0-based).</summary>
    public int Y { get; init; }
    /// <summary>Room width in tiles.</summary>
    public int W { get; init; }
    /// <summary>Room height in tiles.</summary>
    public int H { get; init; }
    /// <summary>What this room contains.</summary>
    public FloorRoomContent Content { get; init; } = FloorRoomContent.Empty;
    /// <summary>Species to spawn. Required when <see cref="Content"/> is <see cref="FloorRoomContent.Encounter"/>.</summary>
    public string? SpeciesId { get; init; }
    /// <summary>
    /// When true the creature starts at 24 % of its scaled HP, placing it in the
    /// wounded zone (&lt;25 %) so <see cref="Commands.Battle.FinishFloorCombat"/> will
    /// offer free recruitment after the fight.
    /// </summary>
    public bool Wounded { get; init; }
    /// <summary>Item type override for <see cref="FloorRoomContent.Item"/> rooms. Defaults to HealingHerb.</summary>
    public string? ItemType { get; init; }
}

/// <summary>
/// A fully authored floor layout loaded from <c>floor_presets.json</c>.
/// When a preset exists for the requested floor number,
/// <see cref="Battle.FloorGenerator"/> uses it instead of procedural generation.
/// </summary>
public sealed record FloorPreset
{
    /// <summary>Floor number this preset applies to (1-based).</summary>
    public int Floor { get; init; }
    /// <summary>Ordered list of rooms; corridors connect each pair in sequence.</summary>
    public IReadOnlyList<FloorPresetRoom> Rooms { get; init; } = Array.Empty<FloorPresetRoom>();
}
