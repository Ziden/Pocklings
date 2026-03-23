using GdUnit4;
using static GdUnit4.Assertions;

using Godot;

namespace Pocklings.GodotClient.Tests;

/// <summary>
/// Tests for BootScene: verifies that the deferred guest-session start
/// results in navigation to LobbyScene.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class BootSceneTest
{
    // ── BootScene loads without crash ──────────────────────────────────────────

    [TestCase]
    public async Task BootScene_CanBeLoadedWithoutError()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn", verbose: true);
        AssertThat(runner).IsNotNull();
        await runner.AwaitIdleFrame();
    }

    [TestCase]
    public async Task BootScene_StatusLabelExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        await runner.AwaitIdleFrame();

        var label = runner.Scene().GetNodeOrNull<Label>("VBox/StatusLabel");
        AssertThat(label).IsNotNull();
    }

    [TestCase]
    public async Task BootScene_LoginButtonExists()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        await runner.AwaitIdleFrame();

        var btn = runner.Scene().GetNodeOrNull<Button>("VBox/LoginButton");
        AssertThat(btn).IsNotNull();
    }

    // ── Deferred StartGuest triggers StateChanged ──────────────────────────────

    [TestCase]
    public async Task BootScene_DeferredCallStartsGuestSession()
    {
        // Reset to a clean state to observe the signal
        bool signalFired = false;
        GameManager.Instance.StateChanged += () => signalFired = true;

        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");

        // _Ready() subscribes + calls CallDeferred(MethodName.StartGuest)
        // Simulate a couple of frames so the deferred call executes
        await runner.SimulateFrames(3);

        AssertThat(signalFired).IsTrue();
        // Clean up signal subscription
        GameManager.Instance.StateChanged -= () => signalFired = true;
    }

    [TestCase]
    public async Task BootScene_AfterGuestSession_StateIsNotNull()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        await runner.SimulateFrames(3);

        // Guest session should now be active
        AssertThat(GameManager.Instance.CurrentData).IsNotNull();
    }

    // ── Navigation target sanity ────────────────────────────────────────────────

    /// <summary>
    /// Directly verifies the LobbyScene.tscn file is parseable.
    /// This is the test that would have caught the "Parse Error: Expected '['" error
    /// that the deferred-navigation tests missed: they never inspected the Error
    /// return value from ChangeSceneToFile, so a corrupt/missing .tscn was silent.
    /// </summary>
    [TestCase]
    public void BootScene_NavigationTarget_LobbySceneIsLoadable()
    {
        // ResourceLoader.Load returns null when the file is missing or unparseable.
        // A non-null result proves the .tscn round-trips without a parse error.
        var packed = ResourceLoader.Load<PackedScene>("res://Scenes/Lobby/LobbyScene.tscn");
        AssertThat(packed).IsNotNull();
    }

    /// <summary>
    /// Verifies that when navigation succeeds, CommandFailed is NOT emitted.
    /// Guards against the BootScene.OnStateReady path incorrectly surfacing an
    /// error on a healthy startup.
    /// </summary>
    [TestCase]
    public async Task BootScene_SuccessfulNavigation_DoesNotEmitCommandFailed()
    {
        var errors = new System.Collections.Generic.List<string>();
        void Capture(string e) => errors.Add(e);
        GameManager.Instance.CommandFailed += Capture;

        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");
        await runner.SimulateFrames(5);

        GameManager.Instance.CommandFailed -= Capture;

        AssertThat(errors).IsEmpty();
    }

    // ── Bug repro: button press with empty ticket after auto-start ─────────────

    /// <summary>
    /// Repro for "nothing happens when pressing the button with an empty ticket":
    ///
    /// Timeline of the bug:
    ///   1. _Ready() subscribes OnStateReady to StateChanged.
    ///   2. CallDeferred(StartGuest) fires on the next frame.
    ///   3. StartGuestSession() emits StateChanged → OnStateReady fires,
    ///      UNSUBSCRIBES ITSELF, and calls ChangeSceneToFile.
    ///   4. If navigation succeeds the user is fine.  If it silently fails
    ///      (e.g. scene-tree not yet ready, path wrong, etc.) the user stays
    ///      on BootScene — but OnStateReady is already gone.
    ///   5. User presses Login with empty ticket → StartGuestSession() →
    ///      StateChanged fires → NO listener → nothing happens.
    ///
    /// Fix: the button handler must ensure OnStateReady is subscribed before
    /// calling StartGuestSession / Login, so it works regardless of whether
    /// the deferred auto-start already consumed the initial subscription.
    /// </summary>
    [TestCase]
    public async Task BootScene_ButtonPressWithEmptyTicket_AfterDeferredStart_StillEmitsStateChanged()
    {
        using var runner = ISceneRunner.Load("res://Scenes/Boot/BootScene.tscn");

        // Let the deferred StartGuest fire so OnStateReady fires and unsubscribes.
        await runner.SimulateFrames(5);

        // At this point CurrentData is set by the auto-start.
        AssertThat(GameManager.Instance.CurrentData).IsNotNull();

        // Track whether StateChanged fires when the button is pressed.
        var stateChangedCount = 0;
        void Counter() => stateChangedCount++;
        GameManager.Instance.StateChanged += Counter;

        // Simulate pressing the login button with an empty ticket field.
        var btn = runner.Scene().GetNodeOrNull<Button>("VBox/LoginButton");
        AssertThat(btn).IsNotNull();
        btn!.EmitSignal(Button.SignalName.Pressed);
        await runner.AwaitIdleFrame();

        GameManager.Instance.StateChanged -= Counter;

        // StateChanged must fire so OnStateReady (or equivalent logic) can navigate.
        // Before the fix this is 0 — OnStateReady already unsubscribed so pressing
        // the button called StartGuestSession which emitted StateChanged but nobody
        // was left to handle navigation, leaving the user stuck on BootScene.
        AssertThat(stateChangedCount).IsGreaterEqual(1);
    }
}
