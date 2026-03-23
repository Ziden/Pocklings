using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Generates a Mystery-Dungeon-style floor layout: rooms connected by
/// corridors, one staircase, and per-room content (encounters or items).
///
/// Each middle room independently decides its content:
///   • Encounter — one enemy creature placed at the room centre.
///   • Item       — a loot item placed at the room centre.
///   • Empty      — nothing (skipped entirely on early floors).
///
/// Deterministic: same seed + floor always produces the same map and party.
/// </summary>
public static class FloorGenerator
{
    public const int Width  = 32;
    public const int Height = 24;

    private const int MinRooms = 4;
    private const int MaxRooms = 8;
    private const int MinRoomSize = 3;
    private const int MaxRoomSize = 7;

    /// <summary>Convenience overload that uses the default catalog configuration.</summary>
    public static GeneratedFloor Generate(int seed, int floor)
    {
        var runtime = PocklingGameRuntime.Default;
        return Generate(seed, floor,
            runtime.Configs.Get<ISpeciesCatalog>(),
            runtime.Configs.Get<IFloorPresetCatalog>());
    }

    public static GeneratedFloor Generate(int seed, int floor, ISpeciesCatalog speciesCatalog,
        IFloorPresetCatalog? presets = null, IGambitCatalog? gambitCatalog = null)
    {
        gambitCatalog ??= PocklingGameRuntime.Default.Configs.Get<IGambitCatalog>();
        if (presets != null && presets.TryGet(floor, out var preset) && preset != null)
            return GenerateFromPreset(preset, floor, speciesCatalog, gambitCatalog);
        var rng   = new DeterministicRng(seed ^ (floor * 1000007), 0);
        var tiles = new TileType[Width * Height]; // all Wall by default

        var rooms = new List<(int x, int y, int w, int h)>();

        // ── Carve rooms ───────────────────────────────────────────────────────
        int roomCount = rng.Next(MinRooms, MaxRooms + 1);
        for (int i = 0; i < roomCount; i++)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int rw = rng.Next(MinRoomSize, MaxRoomSize + 1);
                int rh = rng.Next(MinRoomSize, MaxRoomSize + 1);
                int rx = rng.Next(1, Width  - rw - 1);
                int ry = rng.Next(1, Height - rh - 1);

                if (OverlapsAny(rooms, rx, ry, rw, rh, padding: 1)) continue;

                rooms.Add((rx, ry, rw, rh));
                CarveRoom(tiles, rx, ry, rw, rh);
                break;
            }
        }

        EnsureAtLeastOneRoom(tiles, rooms);

        // ── Connect rooms with corridors ──────────────────────────────────────
        for (int i = 1; i < rooms.Count; i++)
        {
            var (ax, ay, aw, ah) = rooms[i - 1];
            var (bx, by, bw, bh) = rooms[i];

            int cx1 = ax + aw / 2;
            int cy1 = ay + ah / 2;
            int cx2 = bx + bw / 2;
            int cy2 = by + bh / 2;

            // L-shaped corridor
            if (rng.Next(2) == 0)
            {
                CarveHorizontal(tiles, cy1, cx1, cx2);
                CarveVertical(tiles, cx2, cy1, cy2);
            }
            else
            {
                CarveVertical(tiles, cx1, cy1, cy2);
                CarveHorizontal(tiles, cy2, cx1, cx2);
            }
        }

        // ── Place stairs in last room ─────────────────────────────────────────
        var (sx, sy, sw, sh) = rooms[^1];
        var stairsPos = new GridPos(sx + sw / 2, sy + sh / 2);
        tiles[stairsPos.Y * Width + stairsPos.X] = TileType.Stairs;

        // ── Player spawn = centre of first room ───────────────────────────────
        var (px, py, pw, ph) = rooms[0];
        var playerPos = new GridPos(px + pw / 2, py + ph / 2);

        // ── Per-room content assignment ───────────────────────────────────────
        // rooms[0] = player spawn, rooms[^1] = stairs — skip both ends.
        // Each middle room independently rolls: Encounter | Item | Empty.
        var items          = new List<FloorItem>();
        var enemyPositions = new Dictionary<string, GridPos>();
        var enemyIds       = new List<string>();
        var creatures      = new List<CreatureInstance>();

        var contentRng = new DeterministicRng(seed ^ (floor * 3000011) + 0xCAFE, 0);
        int tier       = (floor - 1) / 10;
        var pool       = speciesCatalog.GetEnemyPoolForTier(tier);
        var (damagePct, hpPct) = speciesCatalog.GetFloorModifiers(floor);

        // Guarantee at least one encounter: track whether we've placed one yet.
        bool encounterPlaced = false;

        for (int i = 1; i < rooms.Count - 1; i++)
        {
            var (irx, iry, irw, irh) = rooms[i];
            var centre = new GridPos(irx + irw / 2, iry + irh / 2);
            if (centre == stairsPos) continue; // edge case

            bool isLastMiddle = (i == rooms.Count - 2);

            // Determine room type probabilities by floor band
            RoomContentType type = PickRoomContent(floor, contentRng,
                forceEncounter: !encounterPlaced && isLastMiddle);

            switch (type)
            {
                case RoomContentType.Encounter:
                    var speciesId = pool[contentRng.Next(pool.Count)];
                    int enemyOrdinal = creatures.Count;
                    var creature = StarterFactory.CreateCreature(speciesId, speciesCatalog, gambitCatalog, instanceIndex: enemyOrdinal)
                        with { InstanceId = EnemyInstanceId(floor, enemyOrdinal, speciesId) };

                    if (hpPct != 100)
                    {
                        int scaledHp = Math.Max(1, creature.MaxHp * hpPct / 100);
                        creature = creature with { MaxHp = scaledHp, CurrentHp = scaledHp };
                    }
                    if (damagePct != 100)
                        creature = creature with { DamageMultiplierPercent = damagePct };

                    creatures.Add(creature);
                    enemyPositions[creature.InstanceId] = centre;
                    enemyIds.Add(creature.InstanceId);
                    encounterPlaced = true;
                    break;

                case RoomContentType.Item:
                    var itemDef = PickItemType(floor, contentRng, seed);
                    items.Add(new FloorItem($"item_{floor}_{i}", centre, itemDef));
                    break;

                // RoomContentType.Empty — nothing to place
            }
        }

        // Ensure at least one enemy exists on every floor (safety net if all
        // middle rooms rolled Item or map only has 2 rooms).
        EnsureAtLeastOneEnemy(
            floor,
            tiles,
            playerPos,
            stairsPos,
            pool,
            contentRng,
            speciesCatalog,
            gambitCatalog,
            hpPct,
            damagePct,
            creatures,
            enemyPositions,
            enemyIds);

        var map = new DungeonFloorMap
        {
            Width     = Width,
            Height    = Height,
            Tiles     = tiles,
            SpawnPos = playerPos,
            EntityPositions = enemyPositions,
            EnemyInstanceIds = enemyIds,
            Items = items,
            EnemyParty = Party.FromMembers(creatures),
        };

        return new GeneratedFloor(map);
    }

    // ── Room-content probability tables ──────────────────────────────────────

    // ── Preset-driven generation ──────────────────────────────────────────────

    private static GeneratedFloor GenerateFromPreset(
        FloorPreset preset, int floor, ISpeciesCatalog speciesCatalog, IGambitCatalog gambitCatalog)
    {
        var tiles = new TileType[Width * Height]; // all Wall
        var (damagePct, hpPct) = speciesCatalog.GetFloorModifiers(floor);

        GridPos playerPos    = new(Width / 2, Height / 2);
        int     enemyOrdinal = 0;
        var     items          = new List<FloorItem>();
        var     enemyPositions = new Dictionary<string, GridPos>();
        var     enemyIds       = new List<string>();
        var     creatures      = new List<CreatureInstance>();
        GridPos? prevCentre    = null;

        foreach (var room in preset.Rooms)
        {
            CarveRoom(tiles, room.X, room.Y, room.W, room.H);
            var centre = new GridPos(room.X + room.W / 2, room.Y + room.H / 2);

            // L-shaped corridor from previous room centre
            if (prevCentre.HasValue)
            {
                CarveHorizontal(tiles, prevCentre.Value.Y, prevCentre.Value.X, centre.X);
                CarveVertical(tiles,   centre.X, prevCentre.Value.Y, centre.Y);
            }
            prevCentre = centre;

            switch (room.Content)
            {
                case FloorRoomContent.PlayerSpawn:
                    playerPos = centre;
                    break;

                case FloorRoomContent.Stairs:
                    tiles[centre.Y * Width + centre.X] = TileType.Stairs;
                    break;

                case FloorRoomContent.Encounter when room.SpeciesId is not null:
                    var creature = StarterFactory.CreateCreature(
                            room.SpeciesId, speciesCatalog, gambitCatalog, instanceIndex: enemyOrdinal)
                        with { InstanceId = EnemyInstanceId(floor, enemyOrdinal, room.SpeciesId) };
                    if (hpPct != 100)
                    {
                        int sh = Math.Max(1, creature.MaxHp * hpPct / 100);
                        creature = creature with { MaxHp = sh, CurrentHp = sh };
                    }
                    if (damagePct != 100)
                        creature = creature with { DamageMultiplierPercent = damagePct };
                    if (room.Wounded)
                    {
                        // Start below the 25 % wounded threshold so AutoBattleTick
                        // marks it wounded on the first tick → free recruit on defeat.
                        int woundedHp = Math.Max(1, creature.MaxHp * 24 / 100);
                        creature = creature with { CurrentHp = woundedHp };
                    }
                    creatures.Add(creature);
                    enemyPositions[creature.InstanceId] = centre;
                    enemyIds.Add(creature.InstanceId);
                    enemyOrdinal++;
                    break;

                case FloorRoomContent.Item:
                    items.Add(new FloorItem($"item_f{floor}_{items.Count}", centre,
                        ItemFactory.FromPresetId(room.ItemType, floor)));
                    break;
            }
        }

        var map = new DungeonFloorMap
        {
            Width = Width,
            Height = Height,
            Tiles = tiles,
            SpawnPos = playerPos,
            EntityPositions = enemyPositions,
            EnemyInstanceIds = enemyIds,
            Items = items,
            EnemyParty = Party.FromMembers(creatures),
        };
        return new GeneratedFloor(map);
    }

    // ── Room-content probability tables (procedural) ──────────────────────────

    private enum RoomContentType { Encounter, Item, Empty }

    /// <summary>
    /// Pick the content type for one middle room.
    /// <paramref name="forceEncounter"/> overrides the roll when we must
    /// guarantee at least one encounter for the floor.
    /// </summary>
    private static RoomContentType PickRoomContent(
        int floor, DeterministicRng rng, bool forceEncounter)
    {
        if (forceEncounter) return RoomContentType.Encounter;

        int roll = rng.Next(100);

        // Floor bands: (encounterThreshold, itemThreshold)
        // Anything ≥ itemThreshold → Empty
        var (encounterPct, itemPct) = floor switch
        {
            <= 3  => (50, 100),   // Encounter 50%, Item 50%, Empty  0%
            <= 6  => (55,  90),   // Encounter 55%, Item 35%, Empty 10%
            <= 10 => (65,  90),   // Encounter 65%, Item 25%, Empty 10%
            _     => (70,  90),   // Encounter 70%, Item 20%, Empty 10%
        };

        if (roll < encounterPct) return RoomContentType.Encounter;
        if (roll < itemPct)      return RoomContentType.Item;
        return RoomContentType.Empty;
    }

    private static GameItem PickItemType(int floor, DeterministicRng rng,
        int seed)
    {
        if (floor >= 16)
        {
            int roll = rng.Next(100);
            if (roll < 25) return ItemFactory.GoldCache(floor);
            if (roll < 50) return ItemFactory.HealingHerb;
            if (roll < 70) return ItemFactory.MysteryChest;
            return ItemFactory.MysteryChest;
        }
        if (floor >= 6)
        {
            int roll = rng.Next(100);
            if (roll < 35) return ItemFactory.GoldCache(floor);
            if (roll < 70) return ItemFactory.HealingHerb;
            return ItemFactory.MysteryChest;
        }
        // Floors 1–5: gold or herb only
        return rng.Next(2) == 0 ? ItemFactory.GoldCache(floor) : ItemFactory.HealingHerb;
    }

    /// <summary>
    /// Picks a floor tile that is not the player spawn or the stairs as a
    /// fallback spawn position for the guaranteed-minimum enemy.
    /// </summary>
    private static GridPos FindFallbackPosition(
        TileType[] tiles, GridPos playerPos, GridPos stairsPos)
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width;  x++)
        {
            var p = new GridPos(x, y);
            if (tiles[y * Width + x] == TileType.Floor
                && p != playerPos && p != stairsPos)
                return p;
        }
        return playerPos with { X = playerPos.X + 1 }; // absolute last resort
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static void EnsureAtLeastOneRoom(
        TileType[] tiles,
        List<(int x, int y, int w, int h)> rooms)
    {
        if (rooms.Count > 0) return;

        // Fallback: single central room.
        CarveRoom(tiles, Width / 4, Height / 4, Width / 2, Height / 2);
        rooms.Add((Width / 4, Height / 4, Width / 2, Height / 2));
    }

    private static void EnsureAtLeastOneEnemy(
        int floor,
        TileType[] tiles,
        GridPos playerPos,
        GridPos stairsPos,
        IReadOnlyList<string> pool,
        DeterministicRng contentRng,
        ISpeciesCatalog speciesCatalog,
        IGambitCatalog gambitCatalog,
        int hpPct,
        int damagePct,
        List<CreatureInstance> creatures,
        Dictionary<string, GridPos> enemyPositions,
        List<string> enemyIds)
    {
        if (creatures.Count > 0 || pool.Count == 0) return;

        var fallbackPos = FindFallbackPosition(tiles, playerPos, stairsPos);
        var speciesId = pool[contentRng.Next(pool.Count)];
        int enemyOrdinal = creatures.Count;
        var creature = StarterFactory.CreateCreature(
                speciesId, speciesCatalog, gambitCatalog, instanceIndex: enemyOrdinal)
            with { InstanceId = EnemyInstanceId(floor, enemyOrdinal, speciesId) };

        if (hpPct != 100)
        {
            int scaledHp = Math.Max(1, creature.MaxHp * hpPct / 100);
            creature = creature with { MaxHp = scaledHp, CurrentHp = scaledHp };
        }

        if (damagePct != 100)
            creature = creature with { DamageMultiplierPercent = damagePct };

        creatures.Add(creature);
        enemyPositions[creature.InstanceId] = fallbackPos;
        enemyIds.Add(creature.InstanceId);
    }

    private static void CarveRoom(TileType[] tiles, int x, int y, int w, int h)
    {
        for (int ry = y; ry < y + h; ry++)
        for (int rx = x; rx < x + w; rx++)
            tiles[ry * Width + rx] = TileType.Floor;
    }

    private static void CarveHorizontal(TileType[] tiles, int y, int x1, int x2)
    {
        int minX = Math.Min(x1, x2), maxX = Math.Max(x1, x2);
        for (int x = minX; x <= maxX; x++)
            if (y >= 0 && y < Height && x >= 0 && x < Width)
                tiles[y * Width + x] = TileType.Floor;
    }

    private static void CarveVertical(TileType[] tiles, int x, int y1, int y2)
    {
        int minY = Math.Min(y1, y2), maxY = Math.Max(y1, y2);
        for (int y = minY; y <= maxY; y++)
            if (x >= 0 && x < Width && y >= 0 && y < Height)
                tiles[y * Width + x] = TileType.Floor;
    }

    private static bool OverlapsAny(
        List<(int x, int y, int w, int h)> rooms,
        int rx, int ry, int rw, int rh, int padding)
    {
        foreach (var (ex, ey, ew, eh) in rooms)
        {
            if (rx < ex + ew + padding && rx + rw + padding > ex &&
                ry < ey + eh + padding && ry + rh + padding > ey)
                return true;
        }
        return false;
    }

    private static string EnemyInstanceId(int floor, int ordinal, string speciesId)
        => $"enemy_f{floor}_{ordinal}_{speciesId}";
}
