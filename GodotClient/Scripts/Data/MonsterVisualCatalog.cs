using Pocklings.GameLogic.Models;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Client-side catalogue mapping species IDs to Godot scene path, scale, and Y offset.
/// Rendering-only data lives here so GameLogic stays engine-agnostic.
/// </summary>
public readonly struct MonsterVisualInfo
{
    public MonsterVisualInfo(string scenePath, float scale, float yOffset)
    {
        ScenePath = scenePath;
        Scale = scale;
        YOffset = yOffset;
    }

    public string ScenePath { get; }
    public float Scale { get; }
    public float YOffset { get; }
}

public static class MonsterVisualCatalog
{
    public static readonly MonsterVisualInfo Default =
        new("res://Assets/Monsters/forest_gremlin.tscn", 0.80f, 0.40f);

    private static readonly Dictionary<string, MonsterVisualInfo> BySpecies =
        new(System.StringComparer.OrdinalIgnoreCase)
        {
            ["embrix"]     = new("res://Assets/Monsters/ember_imp.tscn",                0.86f, 0.42f),
            ["tidepaw"]    = new("res://Assets/Monsters/tide_newt.tscn",                0.84f, 0.38f),
            ["thicket"]    = new("res://Assets/Monsters/forest_gremlin.tscn",           0.72f, 0.46f),
            ["grubmite"]   = new("res://Assets/Monsters/cave_spider.tscn",              0.82f, 0.42f),
            ["pebblor"]    = new("res://Assets/Monsters/stone_golem/stone_golem.tscn",  0.84f, 0.36f),
            ["voltick"]    = new("res://Assets/Monsters/cloud_gull.tscn",               0.82f, 0.42f),
            ["mouldrift"]  = new("res://Assets/Monsters/shroom_sprite.tscn",            0.74f, 0.42f),
            ["frostmaw"]   = new("res://Assets/Monsters/frost_rhino.tscn",              0.80f, 0.38f),
            ["cindergate"] = new("res://Assets/Monsters/stone_golem/stone_golem.tscn",  0.90f, 0.38f),
            ["voidscrawl"] = new("res://Assets/Monsters/cave_spider.tscn",              0.92f, 0.42f),
        };

    public static MonsterVisualInfo Resolve(CreatureInstance c)
    {
        if (BySpecies.TryGetValue(c.SpeciesId, out var bySpecies))
            return bySpecies;

        return Default;
    }
}
