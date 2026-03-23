using Godot;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Unified 3-D dungeon world.  Renders the tile grid, fog of war, player and
/// enemy creature tokens all in one <see cref="Node3D"/> — no separate battle
/// arena SubViewport.
///
/// Partial files:
///   DungeonWorld3D.Grid.cs    — tile grid, fog layer (VertexDungeonTile)
///   DungeonWorld3D.Tokens.cs  — creature models positioned on grid tiles
///   DungeonWorld3D.Camera.cs  — isometric follow-camera + combat zoom
///   DungeonWorld3D.Combat.cs  — lunge / shake / VFX (ported from BattleArena3D)
/// </summary>
public partial class DungeonWorld3D : Node3D, IBattleAnimTarget
{
    // ── Grid constants ────────────────────────────────────────────────────────
    internal const float CellSize = 2.0f;   // matches VertexDungeonTile footprint
    internal const float TokenY   = 0.8f;   // creature Y above floor


    // ── Token data (shared across all partial files) ───────────────────────
    private sealed class Token
    {
        public Node3D          Visual           = null!;
        public MeshInstance3D? FlashMesh;
        public bool            UsesFallbackTint;
        public Vector3         Home;
        public GridPos         LastGridPos      = new(-99, -99);
        public bool            IsEnemy;
        public bool            IsAlive  = true;
        public bool            InLos    = true;   // false → enemy outside line of sight
        public int             MaxHp;
        public int             MaxEnergy;
        public Tween?          HpTween;
        public Tween?          MoveTween;
        public Control         Widget      = null!;
        public ProgressBar     HpFill      = null!;
        public ProgressBar     EnergyFill  = null!;
        public Label           NameLbl        = null!;
        public Label           HpValueLbl     = null!;
        public Label           EnergyValueLbl = null!;
    }

    private readonly Dictionary<string, Token> _tokens = new();

    // ── Node refs ─────────────────────────────────────────────────────────────
    private Camera3D?           _cam;
    private DirectionalLight3D? _sun;
    private CanvasLayer?        _hud;

    // ── State ─────────────────────────────────────────────────────────────────
    // Last map snapshot used to skip full grid rebuilds on every step.
    private DungeonFloorMap? _lastMap;
    // ── Coordinate helpers ────────────────────────────────────────────────────

    /// <summary>Grid cell centre at token height.</summary>
    internal static Vector3 GridToWorld(GridPos p)
        => new(p.X * CellSize, TokenY, p.Y * CellSize);

    /// <summary>Grid cell centre at floor level (Y = 0).</summary>
    internal static Vector3 GridToFloor(GridPos p)
        => new(p.X * CellSize, 0f, p.Y * CellSize);

    // ── Godot lifecycle ───────────────────────────────────────────────────────

    public override void _Ready()
    {
        _cam = GetNodeOrNull<Camera3D>("Camera3D");
        _sun = GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");

        _hud = new CanvasLayer { Layer = 10 };
        AddChild(_hud);

        BuildEnvironment();          // Grid.cs  — sky / ambient
        PositionCamera(GridPos.Zero); // Camera.cs — initial camera pose
    }

    /// <summary>
    /// Each frame: project token home positions to viewport pixels so that
    /// 2-D HUD name/HP widgets float above the creature models.
    /// </summary>
    public override void _Process(double _delta)
    {
        if (_cam == null || _hud == null) return;

        foreach (var tok in _tokens.Values)
        {
            if (!GodotObject.IsInstanceValid(tok.Widget)) continue;

            // Use the model's live (animated) position so the widget
            // follows smoothly during the movement tween.
            var  livePos = GodotObject.IsInstanceValid(tok.Visual)
                               ? tok.Visual.GlobalPosition
                               : tok.Home;
            var  worldPt = livePos + new Vector3(0f, 1.6f, 0f);
            bool visible = tok.IsAlive && tok.InLos && !_cam.IsPositionBehind(worldPt);
            tok.Widget.Visible = visible;

            if (visible)
            {
                var screenPos   = _cam.UnprojectPosition(worldPt);
                tok.Widget.Position = new Vector2(
                    screenPos.X - CombatVfxRenderer.WidgetW * 0.5f,
                    screenPos.Y - CombatVfxRenderer.WidgetH - 4f);
            }
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Synchronises the 3-D world to the current <paramref name="state"/>.
    /// Rebuilds the tile grid only when the map identity changes (new floor);
    /// on every call updates fog, token positions, and HP bars.
    /// </summary>
    public void Sync(GameData state)
    {
        var map = state.Get<DungeonFloorMap>();
        if (map.Width == 0) return;

        // Rebuild tile grid only when map layout changes (floor transition).
        bool mapChanged = _lastMap == null
            || _lastMap.Width  != map.Width
            || _lastMap.Height != map.Height
            || !_lastMap.Tiles.SequenceEqual(map.Tiles);

        if (mapChanged)
            BuildGrid(map);          // Grid.cs

        UpdateFog(map);              // Grid.cs
        SyncTokens(state);           // Tokens.cs
        SyncItems(state);            // Items.cs
        FollowPlayer(map.GetPrimaryPlayerPos()); // Camera.cs

        _lastMap = map;
    }

    /// <summary>
    /// Returns a task that completes when all currently-running walk-move tweens
    /// have finished.  Completes immediately if no tokens are moving.
    /// This lets <see cref="DungeonScene"/> wait for the actual tween instead of
    /// using a fixed-duration timer.
    /// </summary>
    public Task AwaitMovementAsync()
    {
        var active = _tokens.Values
            .Where(t => t.MoveTween != null
                     && GodotObject.IsInstanceValid(t.MoveTween)
                     && t.MoveTween.IsRunning())
            .Select(t => t.MoveTween!)
            .ToList();

        if (active.Count == 0) return Task.CompletedTask;

        var tcs       = new TaskCompletionSource();
        int remaining = active.Count;
        foreach (var tw in active)
            tw.Finished += () => { if (--remaining == 0) tcs.SetResult(); };
        return tcs.Task;
    }

    /// <summary>
    /// Implements <see cref="IBattleAnimTarget"/>.
    /// Plays all visual effects for a <see cref="RoundFrame"/> concurrently and
    /// returns when every entry's animation has finished.
    /// </summary>
    public async Task PlayFrameAsync(RoundFrame frame)
    {
        await Task.WhenAll(frame.Entries.Select(PlayEntryAsync));
    }

    private Task PlayEntryAsync(BattleLogEntry entry)
    {
        var tcs = new TaskCompletionSource();
        PlayEvent(entry, tcs.SetResult);
        return tcs.Task;
    }

    /// <summary>
    /// Plays one <see cref="BattleLogEntry"/> visual and calls
    /// <paramref name="onDone"/> when the animation finishes.
    /// Delegates to partial methods in <c>DungeonWorld3D.Combat.cs</c>.
    /// </summary>
    private void PlayEvent(BattleLogEntry entry, Action onDone)
    {
        switch (entry.EventType)
        {
            case BattleEventType.Attack when entry.TargetId != null:
                PlayAttackThenNotify(entry, onDone);
                break;

            case BattleEventType.Move:
                PlayMoveThenNotify(entry, onDone);
                break;

            case BattleEventType.Fainted:
                PlayFaintThenNotify(entry.ActorId, onDone);
                break;

            case BattleEventType.StatusDamage:
            {
                if (entry.Damage > 0 && _tokens.TryGetValue(entry.ActorId, out var sdTok))
                    AnimateHpBar(sdTok, entry.ResultingHp, sdTok.MaxHp);  // Tokens.cs
                goto default;
            }

            default:
                GetTree().CreateTimer(0.20).Timeout += onDone;
                break;
        }
    }
}
