using Godot;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Token-management partial: creates, updates, and destroys 3-D creature visuals
/// and 2-D HUD widgets, with token <see cref="Token.Home"/> derived from the
/// creature's grid position rather than a fixed battle-slot offset.
/// </summary>
public partial class DungeonWorld3D
{
    // ── Synchronise all tokens to current game state ──────────────────────────
    private void SyncTokens(GameData state)
    {
        var map     = state.Get<DungeonFloorMap>();
        var party   = state.Get<Party>();
        var seenIds = new HashSet<string>();
        var primaryPlayerPos = map.GetPrimaryPlayerPos();

        var lead = party.GetSlot(Party.LeaderSlot);
        var leaderPos = lead is null
            ? primaryPlayerPos
            : map.GetEntityPositionOr(lead.InstanceId, primaryPlayerPos);

        // Leader token (slot 0)
        if (lead != null)
        {
            seenIds.Add(lead.InstanceId);
            UpsertToken(lead, leaderPos, isEnemy: false);
        }

        // Followers (slots 1-3) — positions are stored in EntityPositions by MoveOnFloor.
        for (int slot = 1; slot < Party.TotalSlots; slot++)
        {
            var follower = party.GetSlot(slot);
            if (follower == null) continue;

            var followerPos = map.GetEntityPositionOr(follower.InstanceId, leaderPos);
            seenIds.Add(follower.InstanceId);
            UpsertToken(follower, followerPos, isEnemy: false);
        }

        // Enemy tokens — build a one-time lookup so each ID resolves in O(1).
        var enemyById = map.EnemyParty.Members.ToDictionary(m => m.InstanceId);
        foreach (var enemyId in map.EnemyInstanceIds)
        {
            if (!enemyById.TryGetValue(enemyId, out var creature))
                continue;
            if (!map.TryGetEntityPosition(enemyId, out var enemyPos))
                continue;
            seenIds.Add(creature.InstanceId);
            UpsertToken(creature, enemyPos, isEnemy: true);

            // Hide enemy tokens that are outside the player's line of sight.
            if (_tokens.TryGetValue(creature.InstanceId, out var enemyTok))
            {
                int tileKey = enemyPos.Y * map.Width + enemyPos.X;
                bool inLos  = _visibleTiles.Contains(tileKey);
                enemyTok.InLos          = inLos;
                enemyTok.Visual.Visible = inLos;
            }
        }

        // Remove tokens for creatures that are no longer on the floor.
        foreach (var id in _tokens.Keys.Where(k => !seenIds.Contains(k)).ToList())
        {
            if (GodotObject.IsInstanceValid(_tokens[id].Visual))  _tokens[id].Visual.QueueFree();
            if (GodotObject.IsInstanceValid(_tokens[id].Widget))  _tokens[id].Widget.QueueFree();
            _tokens.Remove(id);
        }
    }


    // ── Upsert / Create ───────────────────────────────────────────────────────

    private void UpsertToken(CreatureInstance c, GridPos gridPos, bool isEnemy)
    {
        var   home  = GridToWorld(gridPos);
        Color color = CombatVfxRenderer.GetCreatureColorMobileForest(c);

        bool isNew = !_tokens.TryGetValue(c.InstanceId, out var tok);
        if (isNew)
        {
            tok = CreateToken(c, color, home, isEnemy);
            _tokens[c.InstanceId] = tok;
        }

        // ── Smooth movement + animations ─────────────────────────────────────
        if (isNew)
        {
            // First placement: snap pos, then do a little spawn-pop so the
            // creature doesn't just appear from nowhere.
            tok.Visual.Position    = home;
            tok.Visual.Scale       = Vector3.Zero;

            var spawnTween = tok.Visual.CreateTween();
            spawnTween
                .TweenProperty(tok.Visual, "scale", new Vector3(1.10f, 1.10f, 1.10f), 0.14f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            spawnTween
                .TweenProperty(tok.Visual, "scale", Vector3.One, 0.09f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }
        else if (tok.Home != home)
        {
            // Direction of travel (XZ only for rotation)
            var delta = new Vector3(home.X - tok.Visual.Position.X,
                                    0f,
                                    home.Z - tok.Visual.Position.Z);

            // Keep constant world-space speed (one cell in 0.13 s) regardless of
            // the visual distance — this matters when steps are chained: the visual
            // may still be mid-tween and the distance will be < 1 cell OR > 1 cell
            // when a knockback or long-range warp happens.
            const float BaseTime = 0.13f;
            float moveTime = delta.LengthSquared() > 0.001f
                ? Mathf.Clamp(delta.Length() / CellSize * BaseTime, 0.06f, 0.26f)
                : BaseTime;

            if (delta.LengthSquared() > 0.001f)
            {
                // Facing: atan2(dx, dz) — no negation.
                // Godot: rotation_degrees.y=θ maps local +Z to world (sin θ, 0, cos θ).
                // Grid +Z = world south → θ=0°; grid -Z = north → θ=180°; +X = east → θ=90°; -X = west → θ=-90°.
                float targetY = Mathf.RadToDeg(Mathf.Atan2(delta.X, delta.Z));

                // XZ movement + rotation in parallel
                tok.MoveTween?.Kill();
                tok.MoveTween = tok.Visual.CreateTween().SetParallel(true);
                tok.MoveTween
                    .TweenProperty(tok.Visual, "position:x", home.X, moveTime)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                tok.MoveTween
                    .TweenProperty(tok.Visual, "position:z", home.Z, moveTime)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                tok.MoveTween
                    .TweenProperty(tok.Visual, "rotation_degrees:y", targetY, 0.07f)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

                // Landing squash-stretch: fires once XZ arrives
                tok.MoveTween.SetParallel(false);
                tok.MoveTween.TweenCallback(Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(tok.Visual)) return;
                    var sq = tok.Visual.CreateTween();
                    sq.TweenProperty(tok.Visual, "scale",
                            new Vector3(1.12f, 0.80f, 1.12f), 0.05f)
                        .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                    sq.TweenProperty(tok.Visual, "scale", Vector3.One, 0.10f)
                        .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
                }));

            }
        }

        tok.Home        = home;
        tok.LastGridPos = gridPos;
        tok.IsEnemy     = isEnemy;
        tok.IsAlive     = !c.IsFainted;
        tok.MaxHp       = c.MaxHp;

        if (tok.UsesFallbackTint && tok.FlashMesh?.MaterialOverride is StandardMaterial3D mat)
            mat.AlbedoColor = c.IsFainted ? color.Darkened(0.55f) : color;

        tok.Visual.Visible = !c.IsFainted;
        // Scale is managed by spawn-pop / landing-squash tweens; do not reset here.

        tok.NameLbl.Text = c.Nickname;
        UpdateHpBar(tok, c.CurrentHp, c.MaxHp);
        UpdateEnergyBar(tok, c.CurrentEnergy, c.MaxEnergy);

        if (c.IsFainted) tok.Widget.Visible = false;
    }

    // ── HP / energy icon helpers ──────────────────────────────────────────────

    private void UpdateHpBar(Token tok, int hp, int maxHp)
    {
        tok.HpTween?.Kill();
        tok.HpTween = null;
        tok.HpFill.MaxValue    = maxHp;
        tok.HpFill.Value       = hp;
        tok.HpFill.AddThemeStyleboxOverride("fill", CombatVfxRenderer.HpBarFillStyle(hp, maxHp));
        tok.HpValueLbl.Text    = $"{hp}/{maxHp}";
    }

    private static void UpdateEnergyBar(Token tok, int energy, int maxEnergy)
    {
        tok.EnergyFill.MaxValue    = maxEnergy;
        tok.EnergyFill.Value       = energy;
        tok.EnergyValueLbl.Text    = $"{energy}/{maxEnergy}";
    }

    private void AnimateHpBar(Token tok, int hp, int maxHp)
    {
        tok.HpTween?.Kill();
        tok.HpFill.MaxValue = maxHp;
        tok.HpFill.AddThemeStyleboxOverride("fill", CombatVfxRenderer.HpBarFillStyle(hp, maxHp));
        tok.HpValueLbl.Text = $"{hp}/{maxHp}";
        tok.HpTween = tok.HpFill.CreateTween();
        tok.HpTween.TweenProperty(tok.HpFill, "value", (double)hp, 0.20f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    // ── Token construction ────────────────────────────────────────────────────

    private Token CreateToken(CreatureInstance c, Color color, Vector3 home, bool isEnemy)
    {
        var visual = new Node3D
        {
            Name            = $"{c.InstanceId}_Visual",
            Position        = home,
            // Both player and enemies start facing south (toward camera).
            // Movement tween overwrites this on the first step.
            RotationDegrees = Vector3.Zero,
        };
        AddChild(visual);

        MeshInstance3D? flashMesh = null;
        bool usesFallbackTint = false;

        var visualInfo = MonsterVisualCatalog.Resolve(c);
        if (!TryAttachMonsterScene(visual, visualInfo, color, out flashMesh))
        {
            usesFallbackTint = true;
            var fallback = new MeshInstance3D
            {
                Mesh             = new CapsuleMesh { Height = 1.4f, Radius = 0.38f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
            };
            visual.AddChild(fallback);
            flashMesh = fallback;
        }

        flashMesh ??= CombatVfxRenderer.FindFirstMeshInstance3D(visual);

        var (widget, hpFill, energyFill, nameLbl, hpValueLbl, energyValueLbl) = CombatVfxRenderer.CreateTokenWidget(c.Nickname);
        _hud!.AddChild(widget);

        return new Token
        {
            Visual           = visual,
            FlashMesh        = flashMesh,
            UsesFallbackTint = usesFallbackTint,
            Home             = home,
            IsEnemy          = isEnemy,
            MaxHp            = c.MaxHp,
            MaxEnergy        = c.MaxEnergy,
            Widget           = widget,
            HpFill           = hpFill,
            EnergyFill       = energyFill,
            NameLbl          = nameLbl,
            HpValueLbl       = hpValueLbl,
            EnergyValueLbl   = energyValueLbl,
        };
    }


    private bool TryAttachMonsterScene(
        Node3D visual, MonsterVisualInfo info, Color color, out MeshInstance3D? flashMesh)
    {
        flashMesh = null;

        var packed = CombatVfxRenderer.LoadMonsterScene(info.ScenePath);
        if (packed == null) return false;

        var inst = packed.Instantiate();
        if (inst is not Node3D model) { inst.QueueFree(); return false; }

        model.Scale    = Vector3.One * info.Scale;
        model.Position = new Vector3(0f, info.YOffset, 0f);
        CombatVfxRenderer.ApplyCreaturePaletteGrade(model, color);
        // Rotation is managed on the parent `visual` node; keep model at 0°.

        visual.AddChild(model);
        flashMesh = CombatVfxRenderer.FindFirstMeshInstance3D(model);
        return true;
    }

}



