using Godot;

namespace Pocklings.GodotClient;

/// <summary>
/// Central registry of scene resource paths.
///
/// Use these constants everywhere instead of inline string literals.
/// Rename or reorganise a scene?  Update one constant here instead of
/// hunting across every scene file.  A typo here becomes a compile error,
/// not a silent runtime crash.
/// </summary>
public static class SceneNavigator
{
    public const string Boot            = "res://Scenes/Boot/BootScene.tscn";
    public const string Hub             = "res://Scenes/Hub/HubScene.tscn";
    public const string QuickPrep       = "res://Scenes/QuickPrep/QuickPrepScene.tscn";
    public const string Dungeon         = "res://Scenes/Dungeon/DungeonScene.tscn";
    public const string PostFight       = "res://Scenes/PostFight/PostFightScene.tscn";
    public const string GridAssignment  = "res://Scenes/GridAssignment/GridAssignmentScene.tscn";
    public const string PartyManagement = "res://Scenes/PartyManagement/PartyManagementScene.tscn";
    public const string RuleSheetEditor = "res://Scenes/Hub/RuleSheetEditorScene.tscn";
    public const string Book            = "res://Scenes/Hub/BookScene.tscn";
    public const string SpeciesCatalog  = "res://Scenes/Hub/SpeciesCatalogScene.tscn";

    /// <summary>
    /// Convenience wrapper — navigates and returns the Godot <see cref="Error"/> code.
    /// Log or surface the error when the result is not <see cref="Error.Ok"/>.
    /// </summary>
    public static Error Go(SceneTree tree, string path) => tree.ChangeSceneToFile(path);
}
