using GdUnit4;
using static GdUnit4.Assertions;

using Godot;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Single smoke test suite that validates every scene in the game can be
/// parsed, instantiated, and rendered without errors.
///
/// WHY THIS EXISTS
/// ---------------
/// Godot's scene parser fails silently from C#: ChangeSceneToFile() returns
/// a Godot.Error but throws no exception, so a corrupt or missing .tscn
/// leaves the player stuck with no feedback. Individual scene tests also
/// missed this because they checked state *before* ChangeSceneToFile was
/// called. These tests probe the exact failure point.
///
/// WHAT IS COVERED
/// ---------------
/// 1. Parse layer  – ResourceLoader.Load must return a non-null PackedScene
///                   for every .tscn.  A BOM, encoding error, or syntax
///                   mistake surfaces here.
/// 2. Instantiate  – PackedScene.Instantiate() must not crash (catches
///                   missing node references, script errors in _Init etc.).
/// 3. Ready frame  – ISceneRunner runs _Ready() and one idle frame; catches
///                   null-ref dereferences and Export-wiring failures.
/// 4. Key nodes    – Each scene's required UI nodes must be present so that
///                   navigation handlers have something to wire up to.
/// 5. Full flow    – BootScene → guest session → StateChanged fires → lobby
///                   nav returns Error.Ok (end-to-end happy path).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class SceneFlowSmokeTest
{
    // All game scene paths in navigation order.
    private static readonly string[] AllScenePaths =
    [
        "res://Scenes/Boot/BootScene.tscn",
        "res://Scenes/Lobby/LobbyScene.tscn",
        "res://Scenes/Dungeon/DungeonScene.tscn",
        "res://Scenes/GridAssignment/GridAssignmentScene.tscn",
        "res://Scenes/PartyManagement/PartyManagementScene.tscn",
    ];

    // ── 1. Parse layer ─────────────────────────────────────────────────────────

    [TestCase("res://Scenes/Boot/BootScene.tscn")]
    [TestCase("res://Scenes/Lobby/LobbyScene.tscn")]
    [TestCase("res://Scenes/Dungeon/DungeonScene.tscn")]
    [TestCase("res://Scenes/GridAssignment/GridAssignmentScene.tscn")]
    [TestCase("res://Scenes/PartyManagement/PartyManagementScene.tscn")]
    public void Smoke_SceneFile_ParsesWithoutError(string path)
    {
        // ResourceLoader returns null when the file is missing or unparseable.
        // This is the earliest catch for "Parse Error: Expected '['" and BOM issues.
        var packed = ResourceLoader.Load<PackedScene>(path);
        AssertThat(packed)
            .OverrideFailureMessage($"Scene failed to parse: {path}")
            .IsNotNull();
    }

    // ── 2 + 3. Instantiate + _Ready() ─────────────────────────────────────────

    [TestCase("res://Scenes/Boot/BootScene.tscn")]
    [TestCase("res://Scenes/Lobby/LobbyScene.tscn")]
    [TestCase("res://Scenes/Dungeon/DungeonScene.tscn")]
    [TestCase("res://Scenes/GridAssignment/GridAssignmentScene.tscn")]
    [TestCase("res://Scenes/PartyManagement/PartyManagementScene.tscn")]
    public async Task Smoke_SceneFile_InstantiatesAndRunsReady(string path)
    {
        // ISceneRunner runs Instantiate() + _Ready() + one idle frame.
        // If _Ready() throws (null Export, missing node, etc.) the test fails.
        GameManager.Instance.StartGuestSession(); // ensure state exists
        using var runner = ISceneRunner.Load(path);
        AssertThat(runner)
            .OverrideFailureMessage($"ISceneRunner could not load: {path}")
            .IsNotNull();
        await runner.AwaitIdleFrame();
    }

    // ── 4. Key node presence ───────────────────────────────────────────────────

    [TestCase]
    public async Task Smoke_BootScene_HasRequiredNodes()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        await runner.AwaitIdleFrame();
        var scene = runner.Scene();
        AssertThat(scene.GetNodeOrNull<Label>("VBox/StatusLabel")).IsNotNull();
        AssertThat(scene.GetNodeOrNull<Button>("VBox/LoginButton")).IsNotNull();
        AssertThat(scene.GetNodeOrNull<LineEdit>("VBox/TicketInput")).IsNotNull();
    }

    [TestCase]
    public async Task Smoke_LobbyScene_HasRequiredNodes()
    {
        GameManager.Instance.StartGuestSession();
        using var runner = ISceneRunner.Load("res://Scenes/Lobby/LobbyScene.tscn");
        await runner.AwaitIdleFrame();
        var scene = runner.Scene();
        AssertThat(scene.GetNodeOrNull<Label>("VBox/GoldLabel")).IsNotNull();
        AssertThat(scene.GetNodeOrNull<GridContainer>("VBox/PartyGrid")).IsNotNull();
        AssertThat(scene.GetNodeOrNull<Button>("VBox/ButtonRow/EnterDungeonButton")).IsNotNull();
        AssertThat(scene.GetNodeOrNull<Button>("VBox/ButtonRow/ManageGridButton")).IsNotNull();
    }

    [TestCase]
    public async Task Smoke_DungeonScene_HasRequiredNodes()
    {
        GameManager.Instance.StartGuestSession();
        using var runner = ISceneRunner.Load("res://Scenes/Dungeon/DungeonScene.tscn");
        await runner.AwaitIdleFrame();
        var scene = runner.Scene();
        AssertThat(scene.GetNodeOrNull<Label>("VBox/FloorLabel")).IsNotNull();
    }

    [TestCase]
    public async Task Smoke_GridAssignmentScene_HasRequiredNodes()
    {
        GameManager.Instance.StartGuestSession();
        using var runner = ISceneRunner.Load("res://Scenes/GridAssignment/GridAssignmentScene.tscn");
        await runner.AwaitIdleFrame();
        var scene = runner.Scene();
        AssertThat(scene.GetNodeOrNull<Label>("VBox/TitleLabel")).IsNotNull();
    }

    [TestCase]
    public async Task Smoke_PartyManagementScene_HasRequiredNodes()
    {
        GameManager.Instance.StartGuestSession();
        using var runner = ISceneRunner.Load("res://Scenes/PartyManagement/PartyManagementScene.tscn");
        await runner.AwaitIdleFrame();
        var scene = runner.Scene();
        AssertThat(scene.GetNodeOrNull<Label>("VBox/Title")).IsNotNull();
    }

    // ── 5. Full Boot → Lobby flow ──────────────────────────────────────────────

    /// <summary>
    /// End-to-end happy path:
    ///   BootScene loads → deferred StartGuest fires → StateChanged →
    ///   OnStateReady calls ChangeSceneToFile → must return Error.Ok.
    ///
    /// We verify this by hooking CommandFailed: if ChangeSceneToFile returns
    /// anything other than Ok, BootScene now emits CommandFailed with the error
    /// code. An empty error list means navigation succeeded.
    /// </summary>
    [TestCase]
    public async Task Smoke_BootScene_NavigatesToLobby_WithoutError()
    {
        var errors = new System.Collections.Generic.List<string>();
        void Capture(string e) => errors.Add(e);
        GameManager.Instance.CommandFailed += Capture;

        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        // Give enough frames for: _Ready → CallDeferred → StartGuest →
        // StateChanged → OnStateReady → ChangeSceneToFile
        await runner.SimulateFrames(10);

        GameManager.Instance.CommandFailed -= Capture;

        AssertThat(errors)
            .OverrideFailureMessage(
                $"BootScene navigation emitted CommandFailed: [{string.Join(", ", errors)}]. " +
                "Likely cause: LobbyScene.tscn parse error, missing file, or BOM encoding issue.")
            .IsEmpty();
    }
}
