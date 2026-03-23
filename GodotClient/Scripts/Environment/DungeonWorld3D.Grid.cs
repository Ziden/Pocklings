using Godot;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Grid and environment partial.
/// Builds forest tile visuals, maintains fog-of-war state, and updates fog visibility.
/// </summary>
public partial class DungeonWorld3D
{
    private const int VisionRadius = 8;

    private Node3D? _gridRoot;

    // key = y * map.Width + x
    // Floor/stairs node starts hidden; made visible when its tile is first discovered.
    private readonly Dictionary<int, Node3D>      _floorNodesByKey    = new();
    // Wall face nodes registered under the floor-tile key each face points toward.
    private readonly Dictionary<int, List<Node3D>> _wallFacesByFloorKey = new();
    private readonly HashSet<int>                  _discoveredTiles    = new();

    /// <summary>
    /// Tile keys (y*width+x) currently in the player's line-of-sight this step.
    /// Updated by <see cref="UpdateFog"/> before <see cref="SyncTokens"/> runs
    /// so that token visibility can be gated on this set.
    /// </summary>
    private HashSet<int> _visibleTiles = new();

    /// <summary>Tile keys revealed at least once on this floor (permanent).</summary>
    internal IReadOnlySet<int> DiscoveredTileKeys => _discoveredTiles;

    /// <summary>Tile keys currently in the player's LOS (current step).</summary>
    internal IReadOnlySet<int> VisibleTileKeys => _visibleTiles;

    // Forest pack scene paths
    private const string ForestBase = "res://Assets/Tilesets/Dungeon3D_Forest/Navigation/";
    private const string SceneFloorA = ForestBase + "forest_nav_floor_leaf_litter.tscn";
    private const string SceneFloorB = ForestBase + "forest_nav_floor_leaf_litter_variant_b.tscn";
    private const string SceneFloorC = ForestBase + "forest_nav_floor_rooted.tscn";
    private const string SceneStairs = ForestBase + "forest_nav_stairs_root_down.tscn";
    private const string SceneWallStr = ForestBase + "forest_nav_wall_hedge_stone.tscn";

    // Cached scene resources to avoid repeat loads on floor rebuild.
    private static PackedScene? _sceneFloorPackedA;
    private static PackedScene? _sceneFloorPackedB;
    private static PackedScene? _sceneFloorPackedC;
    private static PackedScene? _sceneStairsPacked;
    private static PackedScene? _sceneWallStraightPacked;

    private static PackedScene LoadPackedScene(ref PackedScene? cache, string path)
    {
        cache ??= ResourceLoader.Load<PackedScene>(path);
        return cache;
    }

    private static uint TileHash(int x, int y)
    {
        unchecked
        {
            return (uint)((x * 73856093) ^ (y * 19349663));
        }
    }

    private static int PickFloorVariant(uint tileHash)
    {
        // Weighted, deterministic mix:
        // 80% leaf litter A (mostly clean), 15% leaf litter B, 5% rooted.
        uint roll = tileHash % 100u;
        if (roll < 80u) return 0;
        if (roll < 95u) return 1;
        return 2;
    }

    // Sky and ambient
    private void BuildEnvironment()
    {
        var env = new WorldEnvironment();
        var e = new Godot.Environment();

        // Forest dungeon atmosphere: black void around explored geometry.
        e.BackgroundMode = Godot.Environment.BGMode.Color;
        e.BackgroundColor = Colors.Black;
        e.AmbientLightSource = Godot.Environment.AmbientSource.Color;
        e.AmbientLightColor = new Color(0.55f, 0.70f, 0.40f);
        e.AmbientLightEnergy = 1.8f;
        env.Environment = e;
        AddChild(env);

        // Point light centered on player (moved in Camera.cs each step).
        bool mobile = OS.HasFeature("mobile");
        _playerLight = new OmniLight3D
        {
            Name = "PlayerLight",
            LightColor = new Color(1.0f, 0.95f, 0.78f),
            LightEnergy = mobile ? 1.9f : 2.5f,
            OmniRange = VisionRadius * CellSize + 8f,
            ShadowEnabled = false,
        };
        AddChild(_playerLight);
    }

    // Expose the player light so Camera.cs can move it each step.
    private OmniLight3D? _playerLight;
    internal void MovePlayerLight(Vector3 worldPos)
    {
        if (_playerLight != null)
            _playerLight.Position = worldPos + new Vector3(0f, 2.5f, 0f);
    }

    // Tile grid
    private void BuildGrid(DungeonFloorMap map)
    {
        _gridRoot?.QueueFree();
        _floorNodesByKey.Clear();
        _wallFacesByFloorKey.Clear();
        _discoveredTiles.Clear();
        _visibleTiles = new();

        _gridRoot = new Node3D { Name = "TileGrid" };

        var floorPackedA  = LoadPackedScene(ref _sceneFloorPackedA, SceneFloorA);
        var floorPackedB  = LoadPackedScene(ref _sceneFloorPackedB, SceneFloorB);
        var floorPackedC  = LoadPackedScene(ref _sceneFloorPackedC, SceneFloorC);
        var stairsPacked  = LoadPackedScene(ref _sceneStairsPacked, SceneStairs);
        var wallStrPacked = LoadPackedScene(ref _sceneWallStraightPacked, SceneWallStr);

        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
        {
            var worldPos = GridToFloor(new GridPos(x, y));
            var tileType = map.TileAt(x, y);

            switch (tileType)
            {
                case TileType.Floor:
                {
                    uint tileHash = TileHash(x, y);
                    PackedScene packed = PickFloorVariant(tileHash) switch
                    {
                        0 => floorPackedA,
                        1 => floorPackedB,
                        _ => floorPackedC,
                    };
                    var node = packed.Instantiate<Node3D>();
                    node.Position = worldPos;
                    node.RotationDegrees = new Vector3(0f, (tileHash & 3u) * 90f, 0f);
                    node.Visible = false;
                    _gridRoot.AddChild(node);
                    _floorNodesByKey[y * map.Width + x] = node;
                    break;
                }
                case TileType.Stairs:
                {
                    var node = stairsPacked.Instantiate<Node3D>();
                    node.Position = worldPos;
                    node.Visible = false;
                    _gridRoot.AddChild(node);
                    _floorNodesByKey[y * map.Width + x] = node;
                    break;
                }
                case TileType.Wall:
                {
                    int gw = map.Width;

                    // Cardinal walkable neighbors.
                    bool nCard = IsFloor(map, x, y - 1);
                    bool sCard = IsFloor(map, x, y + 1);
                    bool eCard = IsFloor(map, x + 1, y);
                    bool wCard = IsFloor(map, x - 1, y);

                    // Interior wall tiles never touch a floor boundary, so skip them.
                    if (!nCard && !sCard && !eCard && !wCard)
                        break;

                    // Hidden floor under the wall so revealed geometry never floats.
                    var wallBase = floorPackedA.Instantiate<Node3D>();
                    wallBase.Position = worldPos;
                    wallBase.RotationDegrees = new Vector3(0f, (TileHash(x, y) & 3u) * 90f, 0f);
                    wallBase.Visible = false;
                    _gridRoot.AddChild(wallBase);

                    const float halfCell = CellSize * 0.5f;

                    // Register a node under a floor-tile key: it becomes visible the moment
                    // that exact floor tile is first discovered. Idempotent (Visible = true
                    // multiple times is fine), so the same node can appear in multiple lists.
                    void Register(Node3D node, int floorKey)
                    {
                        if (!_wallFacesByFloorKey.TryGetValue(floorKey, out var lst))
                            _wallFacesByFloorKey[floorKey] = lst = new List<Node3D>();
                        lst.Add(node);
                    }

                    // Returns a hidden wall segment on a boundary edge.
                    Node3D MakeFace(Vector3 offset, float rotY)
                    {
                        var f = wallStrPacked.Instantiate<Node3D>();
                        f.Position = worldPos + offset;
                        f.RotationDegrees = new Vector3(0f, rotY, 0f);
                        f.Visible = false;
                        _gridRoot.AddChild(f);
                        return f;
                    }

                    // Place one segment per floor-wall boundary edge. Segments are centered
                    // on the cell edge (not on the wall cell center), which avoids the
                    // cross-over artifact caused by overlapping full-width faces.
                    // Push walls back into wall tiles so walkable floor cells stay visually clear,
                    // especially in 1-tile-wide corridors.
                    const float wallInsetIntoWall = 0.44f;
                    float wallEdgeFromCenter = Mathf.Max(0.05f, halfCell - wallInsetIntoWall);

                    if (sCard)
                    {
                        int key = (y + 1) * gw + x;
                        Register(wallBase, key);
                        Register(MakeFace(new Vector3(0f, 0f, +wallEdgeFromCenter), 0f), key);
                    }

                    if (wCard)
                    {
                        int key = y * gw + (x - 1);
                        Register(wallBase, key);
                        Register(MakeFace(new Vector3(-wallEdgeFromCenter, 0f, 0f), 90f), key);
                    }

                    if (nCard)
                    {
                        int key = (y - 1) * gw + x;
                        Register(wallBase, key);
                        Register(MakeFace(new Vector3(0f, 0f, -wallEdgeFromCenter), 180f), key);
                    }

                    if (eCard)
                    {
                        int key = y * gw + (x + 1);
                        Register(wallBase, key);
                        Register(MakeFace(new Vector3(+wallEdgeFromCenter, 0f, 0f), 270f), key);
                    }

                    // hasTile stays false — no fog instance placed for wall tiles.
                    break;
                }
            }

        }

        AddChild(_gridRoot);
    }

    // Returns true when (cx, cy) is a floor or stairs tile. Out-of-bounds is solid.
    private static bool IsFloor(DungeonFloorMap map, int cx, int cy)
    {
        if (cx < 0 || cy < 0 || cx >= map.Width || cy >= map.Height) return false;
        var t = map.TileAt(cx, cy);
        return t == TileType.Floor || t == TileType.Stairs;
    }

    // Visibility — reveal geometry as the player explores.
    private void UpdateFog(DungeonFloorMap map)
    {
        // Recompute LOS (shadowcasting — DungeonWorld3D.Los.cs).
        _visibleTiles = ComputeVisible(map, map.GetPrimaryPlayerPos(), VisionRadius);

        // For each newly discovered tile: unhide the floor/stairs node and any
        // wall faces registered under this tile's key.
        foreach (var key in _visibleTiles)
        {
            if (!_discoveredTiles.Add(key)) continue;

            if (_floorNodesByKey.TryGetValue(key, out var floorNode))
                floorNode.Visible = true;

            if (_wallFacesByFloorKey.TryGetValue(key, out var faces))
            {
                foreach (var n in faces) n.Visible = true;
                _wallFacesByFloorKey.Remove(key);
            }
        }
    }
}
