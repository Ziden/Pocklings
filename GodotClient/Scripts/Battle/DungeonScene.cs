using Godot;
using Pocklings.ClientSdk;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Mystery-Dungeon-style dungeon screen.
///
/// A single unified 3-D world (<see cref="DungeonWorld3D"/>) renders the dungeon
/// tiles, fog of war, creature tokens, AND plays combat animations all in one scene.
///
/// Player navigates with WASD / arrow keys (MoveOnFloor).
/// Each key press is one atomic floor tick: the leader acts, followers act,
/// then each enemy acts. <see cref="FloorTickCompleted"/> carries all animation frames.
///
/// Floor lifecycle:
///   OnReady        → if no FloorMap yet, send StartFloor
///   StairsReached  → send DescendStairs then StartFloor  (next floor)
/// </summary>
public partial class DungeonScene : GameScene
{
    // ── Cached node refs ─────────────────────────────────────────────────────
    private Label?             _floorLbl;
    private Label?             _statusLbl;
    private VBoxContainer?     _logBox;
    private PanelContainer?    _logPanel;
    private HBoxContainer?     _controls;
    private Button?            _abandonBtn;
    private PanelContainer?    _minimapPanel;
    private DungeonWorld3D?    _world;
    private DomainEventRouter? _router;
    private DungeonMinimap?    _minimap;

    // ── Per-frame state ───────────────────────────────────────────────────────
    private bool     _animating     = false;  // true for the full tick: frames + walk tween
    private bool     _transitioning = false;  // true during floor transitions (stairs / abandon)
    private MoveDir? _heldDir;
    private Task     _tickTask      = Task.CompletedTask;  // serialises tick handlers

    // ── Events ────────────────────────────────────────────────────────────────
    public override void RegisterEvents()
    {
        _router = new DomainEventRouter()
            .On<FloorStarted>(_ => RefreshFloor())
            .On<FloorTickCompleted>(OnFloorTickCompleted)
            .On<StairsReached>(OnStairsReached);

        GameManager.Instance.StateChanged     += OnStateChanged;
        GameManager.Instance.RollbackOccurred += OnStateChanged;
        GameManager.Instance.CommandFailed    += OnCommandFailed;
        GameManager.Instance.DomainEventFired += _router.Dispatch;
    }

    public override void UnregisterEvents()
    {
        GameManager.Instance.StateChanged     -= OnStateChanged;
        GameManager.Instance.RollbackOccurred -= OnStateChanged;
        GameManager.Instance.CommandFailed    -= OnCommandFailed;
        GameManager.Instance.DomainEventFired -= _router!.Dispatch;
        _router = null;
    }

    // ── Lifecycle ─────────────────────────────────────────────────────────────
    protected override void OnReady()
    {
        _floorLbl   = GetNodeOrNull<Label>("LogPanel/VBox/FloorLabel");
        _statusLbl  = GetNodeOrNull<Label>("LogPanel/VBox/StatusLabel");
        _logBox     = GetNodeOrNull<VBoxContainer>("LogPanel/VBox/LogScroll/LogBox");
        _logPanel   = GetNodeOrNull<PanelContainer>("LogPanel");
        _controls   = GetNodeOrNull<HBoxContainer>("Controls");
        _abandonBtn = GetNodeOrNull<Button>("Controls/AbandonButton");
        _world        = GetNodeOrNull<DungeonWorld3D>("WorldViewport/SubViewport/DungeonWorld3D");
        _minimapPanel = GetNodeOrNull<PanelContainer>("MinimapPanel");
        _minimap      = GetNodeOrNull<DungeonMinimap>("MinimapPanel/DungeonMinimap");

        if (_abandonBtn != null) _abandonBtn.Pressed += async () =>
        {
            _transitioning = true;
            await GameManager.Instance.SendCommand(new AbandonRun());
            SceneNavigator.Go(GetTree(), SceneNavigator.Hub);
        };

        var state       = GameManager.Instance.CurrentData;
        bool needsFloor = state?.Get<DungeonFloorMap>().Width is null or 0;

        if (state?.Get<DungeonRun>().IsActive == true && needsFloor)
        {
            _ = GameManager.Instance.SendCommand(new StartFloor());
        }
        else
        {
            RefreshFloor();
        }

        UpdateResponsiveHudLayout();
        UpdateHud();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateResponsiveHudLayout();
    }

    // ── Input — floor movement ────────────────────────────────────────────────
    public override void _Input(InputEvent ev)
    {
        if (ev is not InputEventKey k) return;

        MoveDir? dir = null;
        if (k.IsAction("ui_up")    || k.Keycode == Key.W) dir = MoveDir.North;
        if (k.IsAction("ui_down")  || k.Keycode == Key.S) dir = MoveDir.South;
        if (k.IsAction("ui_left")  || k.Keycode == Key.A) dir = MoveDir.West;
        if (k.IsAction("ui_right") || k.Keycode == Key.D) dir = MoveDir.East;
        if (dir == null) return;

        GetViewport().SetInputAsHandled();

        if (!k.Pressed) { if (_heldDir == dir) _heldDir = null; return; }
        if (k.Echo) return;

        _heldDir = dir.Value;
        if (!_animating && !_transitioning) SendMoveCommand(dir.Value);
    }

    // ── Held-key repeat via _Process (fires every frame, gated by _animating) ─
    public override void _Process(double _delta)
    {
        if (_heldDir.HasValue && !_animating && !_transitioning)
            SendMoveCommand(_heldDir.Value);
    }

    private void SendMoveCommand(MoveDir dir)
    {
        _animating = true;  // block _Process immediately; cleared when tick completes
        var playerId = GameManager.Instance.CurrentData?.Get<PlayerState>().AccountId ?? "player";
        _ = GameManager.Instance.SendCommand(new MoveOnFloor(dir, playerId));
    }

    // ── Floor rendering ───────────────────────────────────────────────────────
    private void RefreshFloor()
    {
        var state = GameManager.Instance.CurrentData;
        if (state != null && _world != null
            && state.Get<DungeonFloorMap>().Width > 0)
        {
            _world.Sync(state);
            _minimap?.UpdateMap(state.Get<DungeonFloorMap>(), _world.DiscoveredTileKeys, _world.VisibleTileKeys);
        }
        // RefreshFloor never touches _animating or _transitioning;
        // those are owned exclusively by the tick pipeline and transition handlers.
        UpdateHud();
    }

    // ── Domain event handlers — floor ────────────────────────────────────────
    private void OnStairsReached(StairsReached ev)
    {
        _transitioning = true;
        _heldDir = null;  // don't auto-move during floor transition
        if (_statusLbl != null) _statusLbl.Text = $"Descending to floor {ev.Floor + 1}...";
        GetTree().CreateTimer(0.8).Timeout += async () =>
        {
            await GameManager.Instance.SendCommand(new DescendStairs());
            await GameManager.Instance.SendCommand(new StartFloor());
            _animating     = false;
            _transitioning = false;
            RefreshFloor();
        };
    }

    // ── Domain event handlers — floor tick ───────────────────────────────────
    // Gate: only one tick processes at a time.  A new FloorTickCompleted that arrives
    // while the previous one is still animating is dropped — the state is already
    // committed; we just skip the animation for that tick.
    private void OnFloorTickCompleted(FloorTickCompleted ev)
    {
        if (!_tickTask.IsCompleted) return;
        _tickTask = ProcessTickAsync(ev);
    }

    private async Task ProcessTickAsync(FloorTickCompleted ev)
    {
        _animating = true;
        try
        {
            if (_world != null)
                foreach (var frame in ev.Frames)
                    await _world.PlayFrameAsync(frame);

            // RefreshFloor starts the walk tween.  AwaitMovementAsync waits for it.
            // Both run INSIDE the try so _animating stays true until movement stops,
            // preventing a second Sync() from killing the tween we're waiting on.
            RefreshFloor();
            if (_world != null)
                await _world.AwaitMovementAsync();
        }
        finally
        {
            _animating = false;
        }

        var state = GameManager.Instance.CurrentData;
        if (state?.Get<DungeonRun>().Status == RunStatus.Lost)
        {
            _transitioning = true;
            await ToSignal(GetTree().CreateTimer(0.8), SceneTreeTimer.SignalName.Timeout);
            GoToPostFight();
        }
    }

    // ── State change (rollback / error recovery) ──────────────────────────────
    private void OnStateChanged()
    {
        if (!_animating)
        {
            var state = GameManager.Instance.CurrentData;
            if (state != null && _world != null)
            {
                _world.Sync(state);
                _minimap?.UpdateMap(state.Get<DungeonFloorMap>(), _world.DiscoveredTileKeys, _world.VisibleTileKeys);
            }
            UpdateHud();
        }
    }

    private void OnCommandFailed(string error)
    {
        _animating     = false;
        _transitioning = false;
        if (_statusLbl != null) _statusLbl.Text = "Error: " + error;
    }

    // ── HUD update ────────────────────────────────────────────────────────────
    private void UpdateHud()
    {
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;
        var run = state.Get<DungeonRun>();
        var map = state.Get<DungeonFloorMap>();

        if (_floorLbl   != null) _floorLbl.Text = $"Floor {run.CurrentFloor}";
        if (_abandonBtn != null) _abandonBtn.Visible = run.IsActive;

        if (_logBox != null)
        {
            SyncLogBox(_logBox, map.FullLog);

            // Enable scrolling for overflow
            if (_logBox.GetParent() is ScrollContainer scroll)
                scroll.ScrollVertical = (int)scroll.GetVScrollBar().MaxValue;
        }

        if (_statusLbl != null)
        {
            _statusLbl.Text = run.Status switch
            {
                RunStatus.Active => "",
                RunStatus.Won    => "Floor cleared!",
                RunStatus.Lost   => "Defeated!",
                _                => "",
            };
        }
    }

    private void GoToPostFight() =>
        SceneNavigator.Go(GetTree(), SceneNavigator.PostFight);

    private static void SyncLogBox(VBoxContainer logBox, IReadOnlyList<BattleLogEntry> log)
    {
        while (logBox.GetChildCount() > log.Count)
        {
            var extra = logBox.GetChild(logBox.GetChildCount() - 1);
            logBox.RemoveChild(extra);
            extra.QueueFree();
        }

        for (int i = 0; i < log.Count; i++)
        {
            Label label;
            if (i < logBox.GetChildCount() && logBox.GetChild(i) is Label existing)
            {
                label = existing;
            }
            else
            {
                if (i < logBox.GetChildCount())
                {
                    var nonLabel = logBox.GetChild(i);
                    logBox.RemoveChild(nonLabel);
                    nonLabel.QueueFree();
                }

                label = new Label
                {
                    AutowrapMode = TextServer.AutowrapMode.Word,
                };
                logBox.AddChild(label);
                logBox.MoveChild(label, i);
            }

            var description = log[i].Description;
            if (label.Text != description)
                label.Text = description;
        }
    }

    private void UpdateResponsiveHudLayout()
    {
        if (_logPanel == null || _controls == null || _minimapPanel == null) return;

        Vector2 viewportSize = GetViewportRect().Size;
        bool compactWidth = viewportSize.X < 920f;
        bool portrait = viewportSize.Y >= viewportSize.X;
        bool mobilePortrait = compactWidth && portrait;
        bool mobileLandscape = compactWidth && !portrait;

        if (mobilePortrait)
        {
            // Portrait phones: reserve a taller bottom sheet while preserving top gameplay space.
            _logPanel.AnchorLeft = 0.0f;
            _logPanel.AnchorTop = 1.0f;
            _logPanel.AnchorRight = 1.0f;
            _logPanel.AnchorBottom = 1.0f;
            _logPanel.OffsetLeft = 8.0f;
            _logPanel.OffsetTop = -284.0f;
            _logPanel.OffsetRight = -8.0f;
            _logPanel.OffsetBottom = -8.0f;

            _controls.AnchorLeft = 0.0f;
            _controls.AnchorTop = 1.0f;
            _controls.AnchorRight = 1.0f;
            _controls.AnchorBottom = 1.0f;
            _controls.OffsetLeft = 8.0f;
            _controls.OffsetTop = -342.0f;
            _controls.OffsetRight = -8.0f;
            _controls.OffsetBottom = -292.0f;

            _minimapPanel.AnchorLeft = 1.0f;
            _minimapPanel.AnchorTop = 0.0f;
            _minimapPanel.AnchorRight = 1.0f;
            _minimapPanel.AnchorBottom = 0.0f;
            _minimapPanel.OffsetLeft = -148.0f;
            _minimapPanel.OffsetTop = 8.0f;
            _minimapPanel.OffsetRight = -8.0f;
            _minimapPanel.OffsetBottom = 116.0f;
        }
        else if (mobileLandscape)
        {
            // Bottom sheet log panel on phones, with controls directly above it.
            _logPanel.AnchorLeft = 0.0f;
            _logPanel.AnchorTop = 1.0f;
            _logPanel.AnchorRight = 1.0f;
            _logPanel.AnchorBottom = 1.0f;
            _logPanel.OffsetLeft = 8.0f;
            _logPanel.OffsetTop = -186.0f;
            _logPanel.OffsetRight = -8.0f;
            _logPanel.OffsetBottom = -8.0f;

            _controls.AnchorLeft = 0.0f;
            _controls.AnchorTop = 1.0f;
            _controls.AnchorRight = 1.0f;
            _controls.AnchorBottom = 1.0f;
            _controls.OffsetLeft = 8.0f;
            _controls.OffsetTop = -244.0f;
            _controls.OffsetRight = -8.0f;
            _controls.OffsetBottom = -194.0f;

            _minimapPanel.AnchorLeft = 1.0f;
            _minimapPanel.AnchorTop = 0.0f;
            _minimapPanel.AnchorRight = 1.0f;
            _minimapPanel.AnchorBottom = 0.0f;
            _minimapPanel.OffsetLeft = -136.0f;
            _minimapPanel.OffsetTop = 8.0f;
            _minimapPanel.OffsetRight = -8.0f;
            _minimapPanel.OffsetBottom = 108.0f;
        }
        else
        {
            _logPanel.AnchorLeft = 1.0f;
            _logPanel.AnchorTop = 0.0f;
            _logPanel.AnchorRight = 1.0f;
            _logPanel.AnchorBottom = 1.0f;
            _logPanel.OffsetLeft = -275.0f;
            _logPanel.OffsetTop = 0.0f;
            _logPanel.OffsetRight = 0.0f;
            _logPanel.OffsetBottom = 0.0f;

            _controls.AnchorLeft = 0.0f;
            _controls.AnchorTop = 1.0f;
            _controls.AnchorRight = 1.0f;
            _controls.AnchorBottom = 1.0f;
            _controls.OffsetLeft = 0.0f;
            _controls.OffsetTop = -60.0f;
            _controls.OffsetRight = 0.0f;
            _controls.OffsetBottom = 0.0f;

            _minimapPanel.AnchorLeft = 0.0f;
            _minimapPanel.AnchorTop = 0.0f;
            _minimapPanel.AnchorRight = 0.0f;
            _minimapPanel.AnchorBottom = 0.0f;
            _minimapPanel.OffsetLeft = 0.0f;
            _minimapPanel.OffsetTop = 0.0f;
            _minimapPanel.OffsetRight = 176.0f;
            _minimapPanel.OffsetBottom = 144.0f;
        }

        _world?.RefreshCameraForViewport();
    }
}
