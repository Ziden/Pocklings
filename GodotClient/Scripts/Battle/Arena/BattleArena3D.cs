using Godot;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Full-3D battle arena rendered inside a SubViewport.
///
/// This file owns the public API (<see cref="Sync"/>, <see cref="PlayEvent"/>),
/// Node lifecycle, constants, shared fields, and the <see cref="Token"/> data type.
/// All implementation details live in the focused partial files:
/// <list type="bullet">
///   <item><description><c>BattleArena3D.World.cs</c>  — environment, floor, scenery</description></item>
///   <item><description><c>BattleArena3D.Tokens.cs</c> — token create/update, HP bar, slot helpers</description></item>
///   <item><description><c>BattleArena3D.Anim.cs</c>   — attack/faint/lunge/shake tweens</description></item>
///   <item><description><c>BattleArena3D.Vfx.cs</c>    — damage numbers, type particles</description></item>
/// </list>
/// </summary>
public partial class BattleArena3D : Node3D, IBattleAnimTarget
{
    // ── Grid constants ────────────────────────────────────────────────────────
    private const float ColSpacing   =  2.4f;
    private const float RowSpacing   =  2.2f;
    private const float PlayerFrontZ = -1.8f;
    private const float EnemyFrontZ  =  1.8f;
    private const float TokenY       =  0.8f;
    private const float ArenaHalfX   =  9f;
    private const float ArenaHalfZ   =  9f;

    // ── Token data ────────────────────────────────────────────────────────────
    /// <summary>Per-creature state shared across all partial files.</summary>
    private sealed class Token
    {
        public Node3D         Visual  = null!;
        public MeshInstance3D? FlashMesh;
        public bool           UsesFallbackTint;
        public Vector3        Home;
        public bool           IsEnemy;
        public bool           IsAlive = true;
        public int            MaxHp;
        public int            MaxEnergy;
        public Tween?         HpTween;     // current bar-slide tween; killed before each new one
        // 2-D HUD widgets
        public Control     Widget      = null!;
        public ProgressBar HpFill      = null!;
        public ProgressBar EnergyFill  = null!;
        public Label       NameLbl     = null!;
        public Label       HpValueLbl     = null!;
        public Label       EnergyValueLbl = null!;
    }

    private readonly Dictionary<string, Token> _tokens = new();

    // ── Node refs ─────────────────────────────────────────────────────────────
    private Camera3D?           _cam;
    private DirectionalLight3D? _sun;
    private CanvasLayer?        _hud;   // 2-D overlay inside the SubViewport

    // ── Godot lifecycle ───────────────────────────────────────────────────────
    public override void _Ready()
    {
        _cam = GetNodeOrNull<Camera3D>("Camera3D");
        _sun = GetNodeOrNull<DirectionalLight3D>("SunLight");

        _hud = new CanvasLayer { Layer = 10 };
        AddChild(_hud);

        if (_cam != null)
        {
            _cam.Position = new Vector3(0f, 5f, -14f);
            _cam.LookAt(Vector3.Zero, Vector3.Up);
            _cam.Fov = 62f;
        }

        if (_sun != null)
        {
            _sun.RotationDegrees = new Vector3(-48f, 30f, 0f);
            _sun.LightColor      = new Color(1.00f, 0.95f, 0.80f);
            _sun.LightEnergy     = 1.3f;
            _sun.ShadowEnabled   = true;
        }

        BuildEnvironment();   // World.cs
        BuildArena();         // World.cs
        BuildScenery();       // World.cs
    }

    /// <summary>
    /// Each frame: project every token home to viewport pixels and float its
    /// HUD widget above it.
    /// </summary>
    public override void _Process(double _delta)
    {
        if (_cam == null || _hud == null) return;

        foreach (var tok in _tokens.Values)
        {
            if (!GodotObject.IsInstanceValid(tok.Widget)) continue;

            var  livePos = GodotObject.IsInstanceValid(tok.Visual) ? tok.Visual.GlobalPosition : tok.Home;
            var  worldPt = livePos + new Vector3(0f, 1.6f, 0f);
            bool visible = tok.IsAlive && !_cam.IsPositionBehind(worldPt);
            tok.Widget.Visible = visible;

            if (visible)
            {
                var screenPos = _cam.UnprojectPosition(worldPt);
                tok.Widget.Position = new Vector2(
                    screenPos.X - CombatVfxRenderer.WidgetW * 0.5f,
                    screenPos.Y - CombatVfxRenderer.WidgetH - 4f);
            }
        }
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Rebuilds tokens to match <paramref name="state"/> and resets all
    /// <see cref="Token.DisplayHp"/> values to authoritative HP.
    /// Call after animations complete (not before) to avoid hiding fainted
    /// creatures before their faint animation plays.
    /// </summary>
    public void Sync(GameData state)
    {
        var map     = state.Get<DungeonFloorMap>();
        var seenIds = new HashSet<string>();

        for (int i = 0; i < Party.TotalSlots; i++)
        {
            var c = state.Get<Party>().GetSlot(i);
            if (c == null) continue;
            seenIds.Add(c.InstanceId);
            UpsertToken(c, slot: i, isEnemy: false);  // Tokens.cs
        }

        for (int i = 0; i < map.EnemyParty.Members.Count; i++)
        {
            var c = map.EnemyParty.Members[i];
            seenIds.Add(c.InstanceId);
            UpsertToken(c, slot: i, isEnemy: true);   // Tokens.cs
        }

        foreach (var id in _tokens.Keys.Where(k => !seenIds.Contains(k)).ToList())
        {
            _tokens[id].Visual.QueueFree();
            _tokens[id].Widget.QueueFree();
            _tokens.Remove(id);
        }
    }

    /// <summary>
    /// Plays all visual effects for a <see cref="RoundFrame"/> concurrently and
    /// returns when every entry's animation has finished.
    /// Add new visual effects by adding cases to <see cref="PlayEntryAsync"/>.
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
    /// Plays the visual for a single <see cref="BattleLogEntry"/> and calls
    /// <paramref name="onDone"/> when finished.  Add new visual effects by
    /// adding cases here and implementations in <c>BattleArena3D.Anim.cs</c>
    /// or <c>BattleArena3D.Vfx.cs</c>.
    /// </summary>
    private void PlayEvent(BattleLogEntry entry, Action onDone)
    {
        switch (entry.EventType)
        {
            case BattleEventType.Attack when entry.TargetId != null:
                PlayAttackThenNotify(entry, onDone);            // Anim.cs
                break;

            case BattleEventType.Move:
                PlayMoveThenNotify(entry, onDone);              // Anim.cs
                break;

            case BattleEventType.Fainted:
                PlayFaintThenNotify(entry.ActorId, onDone);    // Anim.cs
                break;

            // Status damage: update bar immediately.
            case BattleEventType.StatusDamage:
            {
                if (entry.Damage > 0 && _tokens.TryGetValue(entry.ActorId, out var sdTok))
                    AnimateHpBar(sdTok, entry.ResultingHp, sdTok.MaxHp);  // Tokens.cs
                goto default;
            }

            default:
                // Non-animated event — brief readable pause before continuing.
                GetTree().CreateTimer(0.20).Timeout += onDone;
                break;
        }
    }
}
