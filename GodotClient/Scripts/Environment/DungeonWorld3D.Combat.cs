using Godot;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Combat animation partial: lunge, shake, flash, faint, and VFX.
///
/// Key difference from BattleArena3D: lunge direction is world-space (from
/// attacker home toward target home) rather than a fixed ±Z axis.
///
/// Timing budget per attack event (concurrent):
///   Lunge : 0.18 s forward + 0.22 s back  = 0.40 s total
///   Shake : 3 × 0.07 s + 0.06 s return   = 0.27 s total
///   onDone fires when BOTH lunge + shake finish (~0.40 s)
/// Timing budget for faint:
///   Shrink + float : 0.25 s
/// </summary>
public partial class DungeonWorld3D
{
    // ── Attack ────────────────────────────────────────────────────────────────

    private void PlayAttackThenNotify(BattleLogEntry entry, Action onDone)
    {
        string attackerId = entry.ActorId;
        string targetId   = entry.TargetId!;
        bool heavyHit     = CombatVfxRenderer.IsHeavyHit(entry);

        bool lunge = false, shake = false;

        void CheckDone()
        {
            if (!lunge || !shake) return;
            if (entry.Damage > 0 && _tokens.TryGetValue(targetId, out var tgtTok))
                AnimateHpBar(tgtTok, entry.ResultingHp, tgtTok.MaxHp);
            onDone();
        }

        _tokens.TryGetValue(attackerId, out var atk);
        _tokens.TryGetValue(targetId,   out var tgt);

        if (atk != null)
        {
            // Dungeon-specific: lunge in the world-space direction toward target.
            var lungeOffset = tgt != null
                ? (tgt.Home - atk.Home).Normalized() * (heavyHit ? 2.0f : 1.6f)
                : Vector3.Forward * 1.6f;

            // Skip lunge if attacker is more than 1.5 tiles from target — anything
            // further looks like a long-range teleport rather than a melee strike.
            bool tooFar = tgt != null &&
                atk.Home.DistanceSquaredTo(tgt.Home) > (1.5f * CellSize) * (1.5f * CellSize);

            if (tooFar)
            {
                CombatVfxRenderer.FlashToken(atk.FlashMesh, 0.14f);   // in-place flash instead of a long lunge
                lunge = true;
                CheckDone();
            }
            else
            {
                LungeToken(atk, lungeOffset, heavyHit, () => { lunge = true; CheckDone(); });
            }
        }
        else
            lunge = true;

        if (tgt != null)
        {
            Color impactColor = new(1.00f, 0.54f, 0.20f);

            if (entry.MoveId != null)
                SpawnHitParticles(tgt.Home, impactColor);

            if (entry.Damage > 0)
            {
                SpawnImpactBurst(tgt.Home, impactColor, heavyHit);
                SpawnDamageNumber(tgt.Home, entry.Damage, entry.HitFlags);
                PunchCamera(positionKick: heavyHit ? 0.26f : 0.16f, fovKick: heavyHit ? 1.7f : 0.9f);
            }

            // Knockback direction: away from attacker, or fall back to +X when unknown.
            var knockbackDir = atk != null
                ? (tgt.Home - atk.Home).Normalized()
                : Vector3.Right;
            if (knockbackDir.LengthSquared() < 0.001f) knockbackDir = Vector3.Right;

            ShakeToken(tgt, heavyHit, knockbackDir, () => { shake = true; CheckDone(); });
        }
        else
            shake = true;

        CheckDone(); // immediate path when both tokens are absent
    }

    // ── Faint ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Animates a positional displacement for <see cref="BattleEventType.Move"/> entries.
    /// Uses <see cref="BattleLogEntry.MoveTo"/> as authoritative destination.
    /// </summary>
    private void PlayMoveThenNotify(BattleLogEntry entry, Action onDone)
    {
        if (!_tokens.TryGetValue(entry.ActorId, out var tok) || !tok.IsAlive)
        {
            onDone();
            return;
        }

        if (entry.MoveTo is not GridPos moveTo)
        {
            GetTree().CreateTimer(0.10).Timeout += onDone;
            return;
        }

        var targetHome = GridToWorld(moveTo);
        if (!GodotObject.IsInstanceValid(tok.Visual))
        {
            tok.Home = targetHome;
            tok.LastGridPos = moveTo;
            onDone();
            return;
        }

        // Attack/faint tweens also drive token position. Wait until they settle.
        if (tok.Visual.HasMeta("tweening"))
        {
            WaitAndPlayMove(tok, moveTo, targetHome, onDone, attempts: 0);
            return;
        }

        TweenMoveTo(tok, moveTo, targetHome, onDone);
    }

    private void WaitAndPlayMove(Token tok, GridPos moveTo, Vector3 targetHome, Action onDone, int attempts)
    {
        if (!GodotObject.IsInstanceValid(tok.Visual))
        {
            tok.Home = targetHome;
            tok.LastGridPos = moveTo;
            onDone();
            return;
        }

        // Upper bound ~0.45 s. After that, snap to destination to avoid stalls.
        if (!tok.Visual.HasMeta("tweening") || attempts >= 9)
        {
            if (attempts >= 9)
            {
                tok.MoveTween?.Kill();
                tok.Visual.Position = targetHome;
            }
            TweenMoveTo(tok, moveTo, targetHome, onDone);
            return;
        }

        GetTree().CreateTimer(0.05).Timeout += () =>
            WaitAndPlayMove(tok, moveTo, targetHome, onDone, attempts + 1);
    }

    private void TweenMoveTo(Token tok, GridPos moveTo, Vector3 targetHome, Action onDone)
    {
        if (!GodotObject.IsInstanceValid(tok.Visual))
        {
            tok.Home = targetHome;
            tok.LastGridPos = moveTo;
            onDone();
            return;
        }

        bool completed = false;
        void Complete()
        {
            if (completed) return;
            completed = true;
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Position = targetHome;
                if (tok.Visual.HasMeta("tweening"))
                    tok.Visual.RemoveMeta("tweening");
            }
            onDone();
        }

        tok.MoveTween?.Kill();

        var from = tok.Visual.Position;
        var delta = new Vector3(targetHome.X - from.X, 0f, targetHome.Z - from.Z);

        tok.Home = targetHome;
        tok.LastGridPos = moveTo;

        if (delta.LengthSquared() <= 0.0001f)
        {
            Complete();
            return;
        }

        float targetY = Mathf.RadToDeg(Mathf.Atan2(delta.X, delta.Z));
        const float moveTime = 0.16f;

        tok.Visual.SetMeta("tweening", true);

        tok.MoveTween = tok.Visual.CreateTween().SetParallel(true);
        tok.MoveTween
            .TweenProperty(tok.Visual, "position:x", targetHome.X, moveTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tok.MoveTween
            .TweenProperty(tok.Visual, "position:z", targetHome.Z, moveTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tok.MoveTween
            .TweenProperty(tok.Visual, "rotation_degrees:y", targetY, 0.08f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        tok.MoveTween.SetParallel(false);
        tok.MoveTween.TweenCallback(Callable.From(() =>
        {
            Complete();
        }));
        GetTree().CreateTimer(moveTime + 0.20).Timeout += Complete;
    }

    private void PlayFaintThenNotify(string instanceId, Action onDone)
    {
        if (!_tokens.TryGetValue(instanceId, out var tok))
        {
            onDone();
            return;
        }

        // Kill any in-flight move tween and snap to home so faint fires at the right tile.
        tok.MoveTween?.Kill();
        if (GodotObject.IsInstanceValid(tok.Visual))
            tok.Visual.Position = tok.Home;

        tok.IsAlive        = false;
        tok.Widget.Visible = false;

        CombatVfxRenderer.FlashToken(tok.FlashMesh, flashDuration: 0.06f);

        var tween = CreateTween().SetParallel(true);

        tween.TweenProperty(tok.Visual, "scale",    new Vector3(0.05f, 0.05f, 0.05f), 0.25f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenProperty(tok.Visual, "position", tok.Home + new Vector3(0f, 0.6f, 0f), 0.25f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Visible  = false;
                tok.Visual.Scale    = Vector3.One;
                tok.Visual.Position = tok.Home;
            }
            onDone();
        }));
    }

    // ── Lunge / Shake / Flash ─────────────────────────────────────────────────

    /// <summary>
    /// Lunges the token by <paramref name="lungeOffset"/> (world-space vector)
    /// and snaps back.  Caller computes direction and magnitude.
    /// </summary>
    private void LungeToken(Token tok, Vector3 lungeOffset, bool heavyHit, Action onDone)
    {
        if (!tok.IsAlive) { onDone(); return; }

        // Kill any in-flight move tween and snap to home so lunge math is accurate.
        tok.MoveTween?.Kill();
        if (GodotObject.IsInstanceValid(tok.Visual))
            tok.Visual.Position = tok.Home;

        var dir = lungeOffset.LengthSquared() > 0.001f ? lungeOffset.Normalized() : Vector3.Forward;
        float windupDist = heavyHit ? 0.22f : 0.14f;
        var windup = tok.Home - dir * windupDist;
        var strike = tok.Home + lungeOffset;
        tok.Visual.SetMeta("tweening", true);

        var tween = CreateTween();
        tween.TweenProperty(tok.Visual, "position", windup, heavyHit ? 0.07f : 0.06f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenProperty(tok.Visual, "position", strike, heavyHit ? 0.15f : 0.18f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(tok.Visual, "position", tok.Home, heavyHit ? 0.20f : 0.22f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual)) tok.Visual.RemoveMeta("tweening");
            onDone();
        }));
    }

    private void ShakeToken(Token tok, bool heavyHit, Vector3 knockbackDir, Action onDone)
    {
        if (!tok.IsAlive) { onDone(); return; }

        // Kill any in-flight move tween and snap to home so shake offsets are accurate.
        tok.MoveTween?.Kill();
        if (GodotObject.IsInstanceValid(tok.Visual))
            tok.Visual.Position = tok.Home;

        tok.Visual.SetMeta("tweening", true);
        CombatVfxRenderer.FlashToken(tok.FlashMesh, flashDuration: heavyHit ? 0.08f : 0.05f);

        if (heavyHit)
        {
            var squash = CreateTween();
            squash.TweenProperty(tok.Visual, "scale", new Vector3(1.14f, 0.86f, 1.14f), 0.06f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            squash.TweenProperty(tok.Visual, "scale", Vector3.One, 0.11f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }

        // Knockback oscillates along the attacker→target axis (XZ plane only).
        var shakeAxis = new Vector3(knockbackDir.X, 0f, knockbackDir.Z).Normalized();
        if (shakeAxis.LengthSquared() < 0.001f) shakeAxis = Vector3.Right;

        float offsetAmt = heavyHit ? 0.40f : 0.28f;
        float beat      = heavyHit ? 0.06f : 0.07f;
        int shakeCount  = heavyHit ? 4 : 3;
        var tween = CreateTween();
        for (int i = 0; i < shakeCount; i++)
        {
            float sign   = (i % 2 == 0) ? 1f : -1f;
            float offset = (i == 0) ? offsetAmt * 1.4f : offsetAmt; // first beat: strong knockback away
            tween.TweenProperty(tok.Visual, "position",
                     tok.Home + shakeAxis * sign * offset, beat)
                 .SetTrans(Tween.TransitionType.Sine);
        }
        tween.TweenProperty(tok.Visual, "position", tok.Home, heavyHit ? 0.07f : 0.06f)
             .SetTrans(Tween.TransitionType.Quad);
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(tok.Visual))
            {
                tok.Visual.Scale = Vector3.One;
                tok.Visual.RemoveMeta("tweening");
            }
            onDone();
        }));
    }

    private void PunchCamera(float positionKick, float fovKick)
    {
        if (_cam == null) return;

        var basePos = _cam.Position;
        float baseFov = _cam.Fov;
        var dir = new Vector3(
            (float)GD.RandRange(-1.0, 1.0),
            (float)GD.RandRange(-0.20, 0.16),
            (float)GD.RandRange(-1.0, 1.0));
        if (dir.LengthSquared() < 0.001f)
            dir = Vector3.Forward;
        dir = dir.Normalized();

        var tween = CreateTween();
        tween.TweenProperty(_cam, "position", basePos + dir * positionKick, 0.04f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(_cam, "fov", baseFov - fovKick, 0.04f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_cam, "position", basePos, 0.11f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(_cam, "fov", baseFov, 0.13f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    // ── Emotes ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Shows a short-lived floating emote label (e.g. "!" or "⚔") above a token.
    /// </summary>
    public void ShowEmote(string instanceId, string text, Color color)
    {
        if (!_tokens.TryGetValue(instanceId, out var tok)) return;
        if (!GodotObject.IsInstanceValid(tok.Visual)) return;

        var label = new Label3D
        {
            Text            = text,
            PixelSize       = 0.010f,
            FontSize        = 64,
            Modulate        = color,
            OutlineSize     = 8,
            OutlineModulate = Colors.Black,
            Billboard       = BaseMaterial3D.BillboardModeEnum.Enabled,
            Shaded          = false,
            NoDepthTest     = true,
            Position        = new Vector3(0f, 1.4f, 0f),
        };
        tok.Visual.AddChild(label);

        var tween = label.CreateTween().SetParallel(true);
        tween.TweenProperty(label, "position:y", 2.2f, 1.0f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "modulate:a", 0.0f, 0.7f)
             .SetDelay(0.3f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(label)) label.QueueFree();
        }));
    }

    // ── VFX ───────────────────────────────────────────────────────────────────

    private void SpawnDamageNumber(Vector3 worldPos, int damage, BattleHitFlags hitFlags)
        => CombatVfxRenderer.SpawnDamageNumber(this, worldPos, damage, hitFlags);

    private void SpawnHitParticles(Vector3 worldPos, Color color)
        => CombatVfxRenderer.SpawnHitParticles(this, worldPos, color);

    private void SpawnImpactBurst(Vector3 worldPos, Color color, bool heavyHit)
        => CombatVfxRenderer.SpawnImpactBurst(this, worldPos, color, heavyHit);
}
