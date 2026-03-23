using Godot;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Item prop partial — creates and removes a glowing orb for each <see cref="FloorItem"/>
/// on the current floor. Called from the main Sync loop alongside SyncTokens.
///
/// Visual language:
///   GoldCache    → warm gold orb
///   HealingHerb  → green orb
///   MysteryChest → white orb (content unknown)
/// </summary>
public partial class DungeonWorld3D
{
    private readonly Dictionary<string, Node3D> _itemNodes = new();

    private static readonly Color ColGold  = new(1.0f, 0.82f, 0.10f);
    private static readonly Color ColHerb  = new(0.15f, 0.90f, 0.25f);
    private static readonly Color ColChest = new(0.95f, 0.95f, 0.95f);

    private void SyncItems(GameData state)
    {
        var map     = state.Get<DungeonFloorMap>();
        var liveIds = new HashSet<string>(map.Items.Select(i => i.Id));

        // Remove nodes for items that were already picked up
        foreach (var id in _itemNodes.Keys.ToList())
        {
            if (liveIds.Contains(id)) continue;
            _itemNodes[id].QueueFree();
            _itemNodes.Remove(id);
        }

        // Create nodes for newly added items
        foreach (var item in map.Items)
        {
            if (_itemNodes.ContainsKey(item.Id)) continue;
            var node = BuildItemNode(item);
            AddChild(node);
            _itemNodes[item.Id] = node;
        }
    }

    private static Node3D BuildItemNode(FloorItem item)
    {
        var root = new Node3D
        {
            Name     = $"Item_{item.Id}",
            Position = new Vector3(item.Pos.X * CellSize, TokenY * 0.35f, item.Pos.Y * CellSize),
        };

        var color = item.Definition.Meta switch
        {
            GoldMeta    => ColGold,
            HealMeta    => ColHerb,
            MysteryMeta => ColChest,
            _           => ColChest,
        };

        // Sphere mesh with emissive material so it glows without needing a strong light
        var mesh = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f },
        };
        var mat = new StandardMaterial3D
        {
            AlbedoColor              = color,
            EmissionEnabled          = true,
            Emission                 = color,
            EmissionEnergyMultiplier = 2.0f,
        };
        mesh.MaterialOverride = mat;
        root.AddChild(mesh);

        // Small point light so the orb illuminates the floor tile beneath it
        root.AddChild(new OmniLight3D
        {
            LightColor  = color,
            LightEnergy = 0.9f,
            OmniRange   = 2.5f,
        });

        return root;
    }
}
