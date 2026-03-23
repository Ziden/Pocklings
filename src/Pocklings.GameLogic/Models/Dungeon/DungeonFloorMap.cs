namespace Pocklings.GameLogic.Models;

/// <summary>Individual tile kinds on a Mystery-Dungeon-style floor.</summary>
public enum TileType : byte
{
    Wall   = 0,
    Floor  = 1,
    Stairs = 2,
}

/// <summary>
/// Immutable snapshot of a procedurally-generated Mystery Dungeon floor.
///
/// Tiles are stored row-major as a flat list: index = Y * Width + X.
/// Creature positions are tracked only in <see cref="EntityPositions"/>.
/// </summary>
public sealed record DungeonFloorMap
{
    public int Width { get; init; }
    public int Height { get; init; }

    /// <summary>Flat row-major tile array. Length == Width * Height.</summary>
    public IReadOnlyList<TileType> Tiles { get; init; } = Array.Empty<TileType>();

    /// <summary>
    /// Authoritative floor position of every creature token keyed by InstanceId.
    /// Includes player-party members and enemy-party members while a floor is active.
    /// </summary>
    public IReadOnlyDictionary<string, GridPos> EntityPositions { get; init; }
        = new Dictionary<string, GridPos>();

    /// <summary>
    /// Enemy creature ids currently alive on this floor.
    /// Positions are always read from <see cref="EntityPositions"/>.
    /// </summary>
    public IReadOnlyList<string> EnemyInstanceIds { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Initial floor spawn tile used before the leader id is bound to an entity.
    /// </summary>
    public GridPos SpawnPos { get; init; }

    /// <summary>
    /// Player-controlled leader creature id for this floor.
    /// </summary>
    public string? PrimaryPlayerInstanceId { get; init; }

    /// <summary>Interactive objects on this floor (removed when picked up).</summary>
    public IReadOnlyList<FloorItem> Items { get; init; } = Array.Empty<FloorItem>();

    /// <summary>Enemy creatures currently alive on this floor.</summary>
    public Party EnemyParty { get; init; } = new();

    /// <summary>Log entries from the most recent <see cref="Commands.AutoBattleTick"/>.</summary>
    public IReadOnlyList<BattleLogEntry> LastRoundLog { get; init; } = Array.Empty<BattleLogEntry>();

    /// <summary>Accumulated floor combat log for display/debug.</summary>
    public IReadOnlyList<BattleLogEntry> FullLog { get; init; } = Array.Empty<BattleLogEntry>();

    /// <summary>
    /// InstanceIds of enemies that were wounded (HP <= 25% of max) at end of last battle round.
    /// </summary>
    public IReadOnlySet<string> WoundedEnemyIds { get; init; } = new HashSet<string>();

    /// <summary>Which enemy was just engaged. Null when not in combat.</summary>
    [Obsolete("No longer used in PMD tick model. Check EnemyInstanceIds.Count instead.")]
    public string? PendingCombatEnemyId { get; init; }

    /// <summary>True when a combat encounter is pending resolution.</summary>
    [Obsolete("No longer used in PMD tick model.")]
    public bool HasPendingCombat => PendingCombatEnemyId is not null;

    public TileType TileAt(GridPos p) => TileAt(p.X, p.Y);

    public TileType TileAt(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            return TileType.Wall;
        return Tiles[y * Width + x];
    }

    public bool IsWalkable(GridPos p) => TileAt(p) != TileType.Wall;

    public GridPos GetPrimaryPlayerPos(string? preferredInstanceId = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredInstanceId)
            && EntityPositions.TryGetValue(preferredInstanceId, out var preferredPos))
            return preferredPos;

        if (!string.IsNullOrWhiteSpace(PrimaryPlayerInstanceId)
            && EntityPositions.TryGetValue(PrimaryPlayerInstanceId, out var primaryPos))
            return primaryPos;

        return SpawnPos;
    }

    public DungeonFloorMap WithPlayerPosition(string playerInstanceId, GridPos pos)
    {
        if (string.IsNullOrWhiteSpace(playerInstanceId))
            throw new InvalidOperationException("Player instance id is required to set player position.");

        var updated = new Dictionary<string, GridPos>(EntityPositions)
        {
            [playerInstanceId] = pos,
        };

        return this with
        {
            EntityPositions = updated,
            PrimaryPlayerInstanceId = playerInstanceId,
        };
    }

    public DungeonFloorMap WithPrimaryPlayerPos(GridPos pos, string? preferredInstanceId = null)
    {
        var playerId = !string.IsNullOrWhiteSpace(preferredInstanceId)
            ? preferredInstanceId
            : PrimaryPlayerInstanceId;

        if (string.IsNullOrWhiteSpace(playerId))
            throw new InvalidOperationException("Primary player instance id is not set on floor map.");

        return WithPlayerPosition(playerId, pos);
    }

    public bool TryGetEntityPosition(string instanceId, out GridPos pos)
        => EntityPositions.TryGetValue(instanceId, out pos);

    public GridPos GetEntityPositionOr(string instanceId, GridPos fallback)
        => EntityPositions.TryGetValue(instanceId, out var pos) ? pos : fallback;

    public bool IsEnemyInstance(string instanceId)
        => EnemyInstanceIds.Contains(instanceId);

    public string? EnemyAt(GridPos p)
        => EnemyInstanceIds.FirstOrDefault(id =>
            EntityPositions.TryGetValue(id, out var pos) && pos == p);

    public FloorItem? ItemAt(GridPos p)
        => Items.FirstOrDefault(i => i.Pos == p);

    public bool HasStairs(GridPos p) => TileAt(p) == TileType.Stairs;
}
